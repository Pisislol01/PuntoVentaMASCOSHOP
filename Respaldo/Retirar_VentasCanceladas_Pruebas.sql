-- Ejecución manual y opcional, solo en MASCOSHOP_Pruebas con las cajas cerradas.
-- Elimina dbo.VentasCanceladas y sus datos de prueba de H01 sin trasladarlos a H02.
-- Ejecutar el lote completo. No se necesita en una instalación nueva.
IF DB_NAME() COLLATE Latin1_General_100_BIN2 <> N'MASCOSHOP_Pruebas'
    THROW 51025, N'El retiro solo se permite en MASCOSHOP_Pruebas.', 1;

DECLARE @anterior int = OBJECT_ID(N'dbo.VentasCanceladas', N'U');
IF @anterior IS NULL
BEGIN
    PRINT N'No hay tabla anterior que retirar.';
    RETURN;
END;

IF COL_LENGTH(N'dbo.Ventas', N'VentaId') IS NULL
    OR TYPE_ID(N'dbo.IdsVentaCancelacion') IS NULL
    OR OBJECT_ID(N'dbo.ReversionesVenta', N'U') IS NULL
    OR OBJECT_ID(N'dbo.VentasNetas', N'V') IS NULL
    THROW 51026, N'Complete las migraciones H01 y H02 antes del retiro.', 1;

-- Evitar borrar una tabla homónima ajena al esquema anterior o romper consultas locales.
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints
               WHERE parent_object_id = @anterior AND type = 'PK' AND name = N'PK_VentasCanceladas')
    OR (SELECT COUNT(*) FROM sys.columns WHERE object_id = @anterior) <> 11
    OR EXISTS (
        SELECT 1 FROM sys.columns WHERE object_id = @anterior
        AND name NOT IN (N'VentaId', N'Folio', N'ID', N'Cantidad', N'Precio', N'Ganancia', N'Fecha',
                         N'TimeStampAlta', N'TimeStampUltimaModificacion', N'FechaCancelacion', N'UsuarioSql'))
    THROW 51027, N'La tabla no coincide con el archivo de H01. Revise el esquema.', 1;

IF EXISTS (SELECT 1 FROM sys.sql_expression_dependencies WHERE referenced_id = @anterior)
    THROW 51028, N'Hay objetos SQL que todavía usan la tabla anterior. Revise las dependencias.', 1;

DROP TABLE dbo.VentasCanceladas;
PRINT N'Se retiró dbo.VentasCanceladas con sus datos de prueba.';
