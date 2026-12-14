# H01 · Cancelación de ventas

Base de desarrollo `MASCOSHOP-v2` en `c770a03`. Se mantiene la regla vigente de cancelar juntas **todas las ventas del día con el mismo producto y cantidad**. En la vista previa aparecen los identificadores, la hora de alta, los importes originales y el total. Enter, Escape o cerrar permiten desistir. Para aplicar se elige **Sí, cancelar todas**.

## Qué se guarda

- `dbo.Ventas.VentaId` es un `bigint IDENTITY` único. Se asigna también a las filas anteriores sin renumerar productos. El índice de búsqueda usa producto, fecha, cantidad y clave de venta. Los insert de ventas manuales y CSV siguen usando sus columnas explícitas.
- `dbo.IdsVentaCancelacion` es un tipo de tabla para enviar las claves confirmadas a SQL Server. La cuenta de la aplicación necesita permisos de ejecución y referencia sobre el tipo, además de lectura y borrado de ventas, lectura e inserción en el archivo y lectura y actualización de inventario.
- `dbo.VentasCanceladas` conserva cada venta original con su `VentaId` como clave primaria, folio común, fecha del servidor y cuenta SQL original. Esta cuenta puede ser compartida. No se asigna una identidad de cajero ni se exige un motivo nuevo.
- La copia de ventas en `Respaldo/Ambientar tablas de pruebas.txt` enumera columnas para admitir el identificador automático. **No ejecutar ese archivo para probar H01**. Su función original es vaciar y recargar tablas y no copia el historial de cancelaciones.

## Secuencia y efectos

1. La consulta inicial fija la fecha de la caja y cierra su conexión antes del diálogo. La confirmación usa esa misma fecha aunque cambie el día. La pantalla no permite elegir fechas pasadas.
2. Tras aceptar, una transacción `SERIALIZABLE` bloquea primero el inventario, después las coincidencias con `UPDLOCK, HOLDLOCK`. Se comparan todas las columnas ordenadas por `VentaId`. Cualquier diferencia exige una vista previa nueva.
3. `DELETE ... OUTPUT DELETED ... INTO` mueve exclusivamente las claves confirmadas al archivo. Se verifica el detalle de ese folio y se suma la cantidad realmente archivada. Se descuenta de `Inventario.Venta` y se suma a `Existencia`. Si falta inventario, el saldo vendido no alcanza, se excede la precisión o falla una escritura, se revierte toda la transacción.
4. El corte, la búsqueda, las ganancias y la caja siguen leyendo las ventas activas. Se retiran exactamente los importes y márgenes registrados, incluso negativos. No se recalculan con precios nuevos. Las marcas de importación CSV se conservan y los kilos regresan a granel sin cerrar bultos.
5. El éxito requiere un commit confirmado o la verificación completa del folio desde otra conexión. Un error durante el commit nunca provoca un segundo intento de escritura. La limpieza mantiene el regreso a Cantidad y el foco en ID producto.

## Resultado incierto

Anotar el folio del aviso. No volver a cancelar hasta que se haya conciliado la operación en la misma base. Sustituir el valor de ejemplo y consultar sin lecturas sucias.

```sql
DECLARE @Folio uniqueidentifier = '00000000-0000-0000-0000-000000000000';
SELECT Folio, VentaId, ID, Fecha, Cantidad, Precio, Ganancia, FechaCancelacion, UsuarioSql
FROM dbo.VentasCanceladas WHERE Folio = @Folio ORDER BY VentaId;
```

Si coinciden todas las filas, la cancelación y la reposición quedaron confirmadas juntas. Si la consulta falla, está vacía o difiere, comprobar que la transacción terminó, revisar ventas activas e inventario con el responsable y mantener suspendido el reintento hasta aclararlo.

## Validación en MASCOSHOP_Pruebas

Desde la raíz, con Windows y SDK .NET 8 o compatible, ejecutar `dotnet run --project Pruebas/H01/H01.csproj -c Release` para reglas e interfaz sin conexión.

Para la integración elegir una de estas dos opciones.

- **Instancia desechable**. Con SQL Server LocalDB instalado, ejecutar `.\Pruebas\H01\ProbarLocalDB.ps1`. Crea una instancia de nombre aleatorio, prepara MASCOSHOP_Pruebas desde el esquema v2, aplica la migración de CSV y dos veces la de H01, ejecuta las pruebas y retira solo esa instancia.
- **Servidor de pruebas existente**. Respaldar MASCOSHOP_Pruebas, cerrar las cajas de prueba y seleccionar esa base en SSMS. Revisar el esquema v2 y ejecutar `Respaldo/Migracion_ImportacionVentasCSV.sql` y `Respaldo/Migracion_CancelacionVentas.sql`. El segundo script verifica el nombre de la base. Ejecutar `dotnet run --project Pruebas/H01/H01.csproj -c Release -- --sql NOMBRE_INSTANCIA` con autenticación integrada. El programa de pruebas fija y valida el catálogo, crea productos sintéticos y limpia sus datos al terminar. Requiere permisos de preparación y limpieza en esa base. No usar otras cajas durante la medición de totales.

| Caso | Qué verificar |
|---|---|
| T05 | Tres ventas de una unidad con cobros de 90, 90.10 y 90 suman 270.10. Desistir conserva todo. Revisar también que al cerrar se seleccione ID producto. |
| T06 | Intercalar una cuarta venta impide aplicar el primer aviso. Un desbordamiento de reposición tras archivar deja las cuatro activas. Dos confirmaciones compiten y solo una repone. El corte baja 360.10 y la ganancia 100.10 aunque se cambie el precio vigente. |
| T07 | Una importación previa conserva su marca. Una confirmación al cambiar de día conserva la fecha inicial. Cancelar 11 kg después de abrir un bulto de 15 kg repone 11 kg a granel. |

GitHub Actions ejecuta la integración de H01 en Windows con LocalDB al cambiar los archivos cubiertos por `.github/workflows/h01.yml` en `MASCOSHOP-v2`. Las pruebas de conciliación inyectan una excepción justo antes y después de un commit real. Comprueban el aviso cuando falta el folio y el reconocimiento de la operación cuando el archivo está completo. No desconectan físicamente la red.

Antes de probar la interfaz verificar que la conexión activa en `ConexionDB.cs` apunta a MASCOSHOP_Pruebas. La configuración normal de la aplicación se conserva.

## Alcance del despliegue

La migración está limitada a pruebas. El despliegue en producción y la integración a `master` quedan pendientes de validación y autorización. No mezclar cajas antiguas y actualizadas. No reiniciar la identidad de ventas ni borrar el archivo de cancelaciones. Si se suspende el piloto, deshabilitar las cancelaciones y conservar las tablas para conciliar. La entrada manual de inventario aún puede sobrescribir un saldo leído antes de una cancelación (H03). Evitarla en paralelo hasta corregir ese flujo por separado.
