-- H01. Seleccionar MASCOSHOP_Pruebas en SSMS. Ejecutar como un solo lote, sin cajas activas.
-- La migración no copia datos de otras bases ni modifica importes o existencias.
SET XACT_ABORT ON;
IF DB_NAME() <> N'MASCOSHOP_Pruebas'
    THROW 51000, N'Seleccione MASCOSHOP_Pruebas antes de migrar.', 1;
IF OBJECT_ID(N'dbo.Ventas', N'U') IS NULL OR OBJECT_ID(N'dbo.Inventario', N'U') IS NULL
    THROW 51001, N'Faltan Ventas o Inventario del esquema v2.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.Ventas', N'VentaId') IS NULL
        ALTER TABLE dbo.Ventas ADD VentaId bigint IDENTITY(1,1) NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Ventas')
                   AND name = N'VentaId' AND system_type_id = TYPE_ID(N'bigint')
                   AND is_identity = 1 AND is_nullable = 0)
        THROW 51002, N'Ventas.VentaId debe ser bigint IDENTITY NOT NULL.', 1;

    -- Compilar los índices después de agregar la columna al esquema existente.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Ventas')
                   AND name = N'UX_Ventas_VentaId')
        EXEC(N'CREATE UNIQUE INDEX UX_Ventas_VentaId ON dbo.Ventas (VentaId);');

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Ventas')
                   AND name = N'IX_Ventas_Cancelacion')
        EXEC(N'CREATE INDEX IX_Ventas_Cancelacion ON dbo.Ventas (ID, Fecha, Cantidad, VentaId)
               INCLUDE (Precio, Ganancia, TimeStampAlta, TimeStampUltimaModificacion);');

    IF TYPE_ID(N'dbo.IdsVentaCancelacion') IS NULL
        EXEC(N'CREATE TYPE dbo.IdsVentaCancelacion AS TABLE (VentaId bigint NOT NULL PRIMARY KEY);');

    -- OUTPUT INTO conserva cada fila original. La PK impide archivar dos veces la misma venta.
    IF OBJECT_ID(N'dbo.VentasCanceladas', N'U') IS NULL
    BEGIN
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
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
