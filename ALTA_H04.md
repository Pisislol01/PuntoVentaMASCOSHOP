# H04 · Alta completa de productos

Referencia de GitHub `d926b05`. La pantalla usa `GestorProductos.DarDeAlta`. Se retiraron las escrituras de alta independientes. Editar precios y registrar entradas de inventario mantienen sus rutas.

## Integridad

- Se validan categoría, subcategoría y nombre con el límite de 255 caracteres, cantidad entera positiva y precios de compra y venta dentro de `decimal(10,2)`. Se conserva el redondeo a centavos. Un valor como 0.001 queda en cero y se rechaza. Un texto que no puede conservarse en las columnas varchar revierte la operación.
- Una transacción serializable reserva el siguiente ID con `UPDLOCK, HOLDLOCK` en la misma conexión que las inserciones. El primer ID es 1. Con productos existentes se usa el máximo más uno. El proceso se detiene si se agotaron los enteros. Los ID históricos se conservan.
- Se escriben producto, inventario y precios. Compra inicial y Venta empiezan en cero. Compra y Existencia reciben las unidades capturadas. Se exige una fila por escritura y se comprueba el registro completo con el mismo ID antes de confirmar. El alta no genera un egreso de caja. Se mantienen las PK y FK actuales.
- Un error de validación o escritura conserva los campos para corregirlos. Si se pierde el acuse del commit, la pantalla muestra el ID que se debe conciliar y se cierra. Consultar el ID y verificar nombre, inventario y ambos precios antes de repetir. No hay reintentos automáticos ni se impone unicidad del nombre comercial.

## Productos anteriores

Con la base `MASCOSHOP_Pruebas` seleccionada, ejecutar [ConciliarAltasProductos.sql](Respaldo/ConciliarAltasProductos.sql). Una fila indica que falta inventario, precios o ambos. La consulta solo lee. Contrastar cada ID con existencias, precios autorizados y documentos de compra. Solicitar revisión del responsable antes de reparar. No dar de alta otra vez el artículo para resolver el faltante. El buscador sigue mostrando productos completos.

## Pruebas

Desde la raíz ejecutar `dotnet run --project Pruebas/H01/H01.csproj -c Release` para la validación sin conexión. Ejecutar `.\Pruebas\H01\ProbarLocalDB.ps1` en Windows para la integración en una instancia temporal con datos sintéticos. La opción habitual `--sql` no agrega restricciones ni productos de H04 a una base preexistente.

| Caso | Comprobación |
|---|---|
| T10, productos | Primera alta en vacío, dos cajas simultáneas, asociación entre ID y artículo, conservación del ID previo. Compras y ajustes pertenecen a otros hallazgos. |
| T11 | Restricciones temporales fuerzan por separado fallos en inventario y precios. Las tres tablas quedan vacías. Se validan límites, texto, visibilidad en caja y pérdida del acuse. |
| T23 | Búsqueda con espacios y apóstrofe, conciliación de los tres tipos de faltantes, fecha sin ventas y comparación monetaria entre detalle y corte con kilos y piezas. |
