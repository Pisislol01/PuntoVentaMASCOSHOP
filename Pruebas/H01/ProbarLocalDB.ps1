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
    dotnet run --project "$PSScriptRoot\H01.csproj" -c Release -- --localdb-temporal $servidor
    if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas de integración.' }
    # Comprobar la actualización en una base que ya contiene ventas y reversiones.
    Invoke-H01Lote MASCOSHOP_Pruebas (Get-Content -Raw -Encoding UTF8 -LiteralPath "$raiz\Respaldo\Migracion_ReversionesVenta.sql")
    Invoke-H01Lote MASCOSHOP_Pruebas @'
        IF (SELECT COUNT(*) FROM dbo.ReversionesVenta) <> 3
           OR (SELECT COUNT(*) FROM dbo.Ventas) <> 7
           OR (SELECT COUNT(*) FROM dbo.VentasNetas) <> 4
           THROW 51024, N'No se conservaron los datos tras repetir la migración H02.', 1;
'@
} finally {
    # Esta instancia temporal es exclusiva de la ejecución actual.
    try {
        Invoke-H01Lote master 'DROP DATABASE IF EXISTS MASCOSHOP_Pruebas;'
    } finally {
        & $localdb stop $instancia
        & $localdb delete $instancia
    }
}
