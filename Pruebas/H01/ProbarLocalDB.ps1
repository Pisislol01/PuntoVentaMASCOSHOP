# Requiere Windows, SQL Server LocalDB y SDK .NET 8 o compatible.
$ErrorActionPreference = 'Stop'
$localdb = (Get-Command SqlLocalDB.exe -ErrorAction Stop).Source
$instancia = 'H01_' + [guid]::NewGuid().ToString('N')
$servidor = "(localdb)\$instancia"
$raiz = (Resolve-Path "$PSScriptRoot\..\..").Path

function Invoke-H01Lote([string]$Base, [string]$Sql) {
    $conexion = [System.Data.SqlClient.SqlConnection]::new(
        "Data Source=$servidor;Initial Catalog=$Base;Integrated Security=True;Pooling=False;Connect Timeout=30")
    try {
        $conexion.Open()
        $comando = $conexion.CreateCommand()
        $comando.CommandText = $Sql
        [void]$comando.ExecuteNonQuery()
    } finally {
        $conexion.Dispose()
    }
}

& $localdb create $instancia -s
if ($LASTEXITCODE -ne 0) { throw 'No se pudo crear la instancia temporal.' }
try {
    Invoke-H01Lote master 'CREATE DATABASE MASCOSHOP_Pruebas;'
    foreach ($archivo in @('crear tablas MASCOSHOP v2.0.txt', 'Migracion_ImportacionVentasCSV.sql',
                            'Migracion_CancelacionVentas.sql', 'Migracion_CancelacionVentas.sql',
                            'Migracion_ReversionesVenta.sql', 'Migracion_ReversionesVenta.sql')) {
        Invoke-H01Lote MASCOSHOP_Pruebas (Get-Content -Raw -Encoding UTF8 -LiteralPath "$raiz\Respaldo\$archivo")
    }
    $sinArchivoAnterior = @'
        IF OBJECT_ID(N'dbo.VentasCanceladas', N'U') IS NOT NULL
            THROW 51029, N'El esquema vigente no debe crear ni requerir el archivo de H01.', 1;
'@
    Invoke-H01Lote MASCOSHOP_Pruebas $sinArchivoAnterior
    Write-Host 'OK  Instalacion nueva sin archivo de H01'

    dotnet run --project "$PSScriptRoot\H01.csproj" -c Release -- --localdb-temporal $servidor
    if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas de integración.' }

    # Simular una instalación anterior solo en esta instancia desechable, con datos de H02.
    $retiro = Get-Content -Raw -Encoding UTF8 -LiteralPath "$raiz\Respaldo\Retirar_VentasCanceladas_Pruebas.sql"
    Invoke-H01Lote MASCOSHOP_Pruebas @'
        CREATE TABLE dbo.VentasCanceladas (
            VentaId bigint NOT NULL CONSTRAINT PK_VentasCanceladas PRIMARY KEY,
            Folio uniqueidentifier NOT NULL,
            ID int NOT NULL,
            Cantidad decimal(10,2) NOT NULL,
            Precio decimal(10,2) NOT NULL,
            Ganancia decimal(10,2) NOT NULL,
            Fecha date NOT NULL,
            TimeStampAlta datetime NOT NULL,
            TimeStampUltimaModificacion datetime NOT NULL,
            FechaCancelacion datetime2(3) NOT NULL DEFAULT SYSDATETIME(),
            UsuarioSql sysname NOT NULL DEFAULT ORIGINAL_LOGIN()
        );
        CREATE INDEX IX_VentasCanceladas_Folio ON dbo.VentasCanceladas (Folio, VentaId);
        INSERT dbo.VentasCanceladas (VentaId, Folio, ID, Cantidad, Precio, Ganancia, Fecha,
                                     TimeStampAlta, TimeStampUltimaModificacion)
        VALUES (-1, NEWID(), 1, 1, 15, 2, GETDATE(), GETDATE(), GETDATE());
'@
    Invoke-H01Lote MASCOSHOP_Pruebas 'CREATE VIEW dbo.PruebaDependencia AS SELECT VentaId FROM dbo.VentasCanceladas;'
    try {
        Invoke-H01Lote MASCOSHOP_Pruebas $retiro
        throw 'Se permitio retirar la tabla con una vista dependiente.'
    } catch {
        if ($_.Exception.GetBaseException().Number -ne 51028) { throw }
    }
    Invoke-H01Lote MASCOSHOP_Pruebas @'
        IF NOT EXISTS (SELECT 1 FROM dbo.VentasCanceladas WHERE VentaId = -1)
            THROW 51030, N'El rechazo debe conservar la fila de prueba.', 1;
        DROP VIEW dbo.PruebaDependencia;
'@
    Write-Host 'OK  Se rechaza el retiro si hay una vista dependiente'

    Invoke-H01Lote MASCOSHOP_Pruebas $retiro
    Invoke-H01Lote MASCOSHOP_Pruebas $sinArchivoAnterior
    Invoke-H01Lote MASCOSHOP_Pruebas $retiro
    Invoke-H01Lote MASCOSHOP_Pruebas (Get-Content -Raw -Encoding UTF8 -LiteralPath "$raiz\Respaldo\Migracion_CancelacionVentas.sql")
    Invoke-H01Lote MASCOSHOP_Pruebas (Get-Content -Raw -Encoding UTF8 -LiteralPath "$raiz\Respaldo\Migracion_ReversionesVenta.sql")
    Invoke-H01Lote MASCOSHOP_Pruebas @'
        IF (SELECT COUNT(*) FROM dbo.ReversionesVenta) <> 3
           OR (SELECT COUNT(*) FROM dbo.ImportacionVentasCSV) <> 3
           OR NOT EXISTS (SELECT 1 FROM dbo.Inventario WHERE ID = 1 AND Existencia = 5.50)
           OR (SELECT COUNT(*) FROM dbo.Ventas) <> 7
           OR (SELECT COUNT(*) FROM dbo.VentasNetas) <> 4
           THROW 51024, N'No se conservaron los datos del esquema vigente.', 1;
'@
    Invoke-H01Lote MASCOSHOP_Pruebas $sinArchivoAnterior
    Write-Host 'OK  Retiro repetible, H01 y H02 no recrean el archivo y conservan ventas, reversiones, inventario y CSV'
} finally {
    # Esta instancia temporal es exclusiva de la ejecución actual.
    try {
        Invoke-H01Lote master 'DROP DATABASE IF EXISTS MASCOSHOP_Pruebas;'
    } finally {
        & $localdb stop $instancia
        & $localdb delete $instancia
    }
}
