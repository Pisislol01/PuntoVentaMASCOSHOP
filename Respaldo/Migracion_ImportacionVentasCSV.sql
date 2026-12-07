-- Ejecutar primero en MASCOSHOP_Pruebas y después, tras validar, en MASCOSHOP.
-- Seleccionar la base de datos correcta en SSMS antes de ejecutar.
-- No modifica ni elimina las tablas de ventas e inventario existentes.
IF OBJECT_ID(N'dbo.ImportacionVentasCSV', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ImportacionVentasCSV (
        HuellaArchivo binary(32) NOT NULL,
        Linea bigint NOT NULL,
        FechaRegistro datetime2(0) NOT NULL DEFAULT SYSDATETIME(),
        CONSTRAINT PK_ImportacionVentasCSV PRIMARY KEY (HuellaArchivo, Linea)
    );
END;
