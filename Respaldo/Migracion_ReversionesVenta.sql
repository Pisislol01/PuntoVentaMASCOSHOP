-- H02. Un lote, después de Migracion_CancelacionVentas.sql y con las cajas cerradas.
-- Las cancelaciones históricas de H01 siguen en VentasCanceladas.
SET XACT_ABORT ON;
IF DB_NAME() <> N'MASCOSHOP_Pruebas'
    THROW 51020, N'Seleccione MASCOSHOP_Pruebas antes de migrar.', 1;
IF COL_LENGTH(N'dbo.Ventas', N'VentaId') IS NULL
    OR TYPE_ID(N'dbo.IdsVentaCancelacion') IS NULL
    OR OBJECT_ID(N'dbo.VentasCanceladas', N'U') IS NULL
    THROW 51021, N'Aplique primero Migracion_CancelacionVentas.sql (H01).', 1;

BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.ReversionesVenta', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.ReversionesVenta (
            VentaId bigint NOT NULL CONSTRAINT PK_ReversionesVenta PRIMARY KEY,
            Folio uniqueidentifier NOT NULL,
            Motivo nvarchar(250) NOT NULL,
            Operador nvarchar(256) NOT NULL,
            UsuarioSql sysname NOT NULL DEFAULT ORIGINAL_LOGIN(),
            FechaCancelacion datetime2(3) NOT NULL DEFAULT SYSDATETIME(),
            CONSTRAINT FK_ReversionesVenta_Ventas FOREIGN KEY (VentaId) REFERENCES dbo.Ventas(VentaId),
            CONSTRAINT CK_ReversionesVenta_Motivo CHECK (LEN(LTRIM(RTRIM(Motivo))) > 0),
            CONSTRAINT CK_ReversionesVenta_Operador CHECK (LEN(LTRIM(RTRIM(Operador))) > 0)
        );
        CREATE INDEX IX_ReversionesVenta_Folio ON dbo.ReversionesVenta (Folio, VentaId);
    END;

    -- Fallar si una instalación previa no garantiza la correspondencia una a una.
    IF NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys fk
        JOIN sys.foreign_key_columns c ON c.constraint_object_id = fk.object_id
        WHERE fk.parent_object_id = OBJECT_ID(N'dbo.ReversionesVenta')
          AND fk.referenced_object_id = OBJECT_ID(N'dbo.Ventas')
          AND fk.is_disabled = 0 AND fk.is_not_trusted = 0
          AND fk.delete_referential_action = 0
          AND COL_NAME(c.parent_object_id, c.parent_column_id) = N'VentaId'
          AND COL_NAME(c.referenced_object_id, c.referenced_column_id) = N'VentaId')
        OR NOT EXISTS (
        SELECT 1 FROM sys.indexes i
        WHERE i.object_id = OBJECT_ID(N'dbo.ReversionesVenta') AND i.is_primary_key = 1
          AND i.is_disabled = 0 AND INDEX_COL(N'dbo.ReversionesVenta', i.index_id, 1) = N'VentaId'
          AND INDEX_COL(N'dbo.ReversionesVenta', i.index_id, 2) IS NULL)
        THROW 51022, N'Revise la clave única y la referencia de ReversionesVenta.', 1;

    EXEC(N'CREATE OR ALTER VIEW dbo.VentasNetas AS
        SELECT v.VentaId, v.ID, v.Cantidad, v.Precio, v.Ganancia, v.Fecha,
               v.TimeStampAlta, v.TimeStampUltimaModificacion
        FROM dbo.Ventas AS v
        WHERE NOT EXISTS (SELECT 1 FROM dbo.ReversionesVenta AS r WHERE r.VentaId = v.VentaId);');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
