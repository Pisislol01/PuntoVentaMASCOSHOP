-- Solo diagnóstico. Revisar cada ID con el responsable antes de cualquier reparación.
IF DB_NAME() <> N'MASCOSHOP_Pruebas'
    THROW 51044, N'Seleccione MASCOSHOP_Pruebas para conciliar productos.', 1;

SELECT p.ID, p.Producto, p.Categoria, p.Subcategoria,
       CONVERT(bit, CASE WHEN i.ID IS NULL THEN 1 ELSE 0 END) AS FaltaInventario,
       CONVERT(bit, CASE WHEN r.ID IS NULL THEN 1 ELSE 0 END) AS FaltanPrecios,
       i.Existencia, r.Precio_compra, r.Precio_venta
FROM dbo.Productos AS p
LEFT JOIN dbo.Inventario AS i ON i.ID = p.ID
LEFT JOIN dbo.Precios AS r ON r.ID = p.ID
WHERE i.ID IS NULL OR r.ID IS NULL
ORDER BY p.ID;
