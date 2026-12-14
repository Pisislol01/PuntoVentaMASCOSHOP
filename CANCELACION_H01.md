# H01 y H02 · Cancelación de ventas

Referencia de GitHub `b92b611`. Se conserva la decisión del propietario de cancelar **únicamente el grupo completo del día con el mismo producto y cantidad**. Se incluyen las ventas por importe que coincidan en cantidad y las ventas importadas para ese día. La caja no permite elegir fechas pasadas.

## Operación y registro

1. La vista previa fija la fecha de la caja, consulta las ventas netas y libera la conexión antes del diálogo. Revisar identificadores, horas de alta, cantidades, importes originales y totales. Para desistir usar **Volver sin cancelar**, Escape o cerrar. Volver es la opción predeterminada.
2. Para confirmar se exige un motivo de hasta 250 caracteres y la acción **Sí, cancelar todas**. La cuenta de Windows identifica al operador. SQL Server registra también el inicio de sesión original. Una cuenta compartida no identifica a una persona concreta.
3. La transacción serializable bloquea el inventario y vuelve a consultar el grupo con `UPDLOCK, HOLDLOCK` usando la fecha inicial, incluso después de medianoche. Se comparan todas las columnas en orden de `VentaId`. Si algo cambió se requiere una nueva vista previa.
4. Solo se registran reversiones para las claves confirmadas. Se verifica el detalle del folio, se descuenta la cantidad de `Inventario.Venta` y se suma a `Existencia`. Un fallo de escritura, saldo insuficiente o desbordamiento revierte todo. Los kilos vuelven a granel y el bulto queda abierto. Se conserva la marca de cada línea CSV.
5. Tras confirmar o desistir se restablecen el modo Cantidad y el foco en ID producto. Si se pierde el acuse del commit se consulta el folio en otra conexión sin repetir la escritura.

## Estructura y compatibilidad

- H01 agrega `dbo.Ventas.VentaId` como bigint IDENTITY único sin renumerar productos, el índice de búsqueda y el tipo de tabla `dbo.IdsVentaCancelacion`.
- H02 conserva los originales en `dbo.Ventas`. La clave primaria de `dbo.ReversionesVenta` es `VentaId` y referencia la venta. Cada grupo comparte folio, fecha del servidor, motivo y operador.
- La vista `dbo.VentasNetas` excluye las ventas revertidas. Caja, corte, ganancias, detalle y vista previa la consultan. Se quitan los importes y márgenes originales, incluso negativos, sin recalcular a precios actuales. Revisar cualquier reporte externo que sume `dbo.Ventas` directamente porque mostraría cifras brutas.
- Para cancelar se requiere ejecución y referencia sobre el tipo, lectura de ventas y vista neta, lectura e inserción de reversiones y lectura y actualización de inventario. Ya no se necesita borrar ventas.
- No usar `Respaldo/Ambientar tablas de pruebas.txt`. Su operación histórica vacía y recarga tablas sin trasladar las reversiones. Ahora se detiene antes de vaciar tablas si detecta H02.

## Retiro del archivo anterior en pruebas

Las instalaciones nuevas solo necesitan las migraciones CSV, H01 y H02. Ninguna crea ni exige la tabla anterior. Aplicar las migraciones normales a una base existente conserva sus datos.

Si la base de pruebas aún tiene `dbo.VentasCanceladas` con datos descartables, cerrar las cajas y seleccionar `MASCOSHOP_Pruebas` en SSMS. Con H02 ya instalado, ejecutar completo [Retirar_VentasCanceladas_Pruebas.sql](Respaldo/Retirar_VentasCanceladas_Pruebas.sql). Si falta H02, aplicarlo primero según el orden indicado abajo.

**Este paso elimina la tabla anterior con todas sus filas sin migrarlas.** No usarlo para históricos que deban conservarse. El script comprueba el catálogo, la presencia de H02, la clave y columnas del archivo anterior y las dependencias registradas en SQL Server. Si la tabla ya no existe, termina sin cambios. Los reportes externos o el SQL dinámico pueden requerir revisión independiente.

La prueba en LocalDB comprueba la instalación sin la tabla, el rechazo ante una vista dependiente y el retiro repetido con datos sintéticos. Reaplicar H01 y H02 no vuelve a crear la tabla. La opción `--sql` no ejecuta el retiro.

## Resultado incierto

Anotar el folio del aviso. No volver a cancelar hasta conciliar la operación en la misma base. Sustituir el ejemplo y consultar sin lecturas sucias.

```sql
DECLARE @Folio uniqueidentifier = '00000000-0000-0000-0000-000000000000';
SELECT r.Folio, v.VentaId, v.ID, v.Fecha, v.Cantidad, v.Precio, v.Ganancia,
       r.FechaCancelacion, r.Motivo, r.Operador, r.UsuarioSql
FROM dbo.ReversionesVenta r JOIN dbo.Ventas v ON v.VentaId = r.VentaId
WHERE r.Folio = @Folio ORDER BY v.VentaId;
```

Si coinciden todas las filas se confirmaron juntos el grupo y la reposición. Ante una consulta fallida, vacía o distinta, comprobar que terminó la transacción y revisar ventas e inventario con el responsable antes de repetir.

## Validación en MASCOSHOP_Pruebas

- **Sin conexión**. Desde la raíz en Windows ejecutar `dotnet run --project Pruebas/H01/H01.csproj -c Release`.
- **LocalDB temporal**. Ejecutar `.\Pruebas\H01\ProbarLocalDB.ps1` con SQL Server LocalDB y .NET 8 o compatible. Crea una instancia de nombre aleatorio, prepara la base v2, aplica CSV, H01 y H02, repite migraciones, prueba con datos sintéticos y retira solo esa instancia. GitHub Actions usa este procedimiento en `MASCOSHOP-v2`.
- **Servidor de pruebas existente**. Respaldar, cerrar las cajas y seleccionar `MASCOSHOP_Pruebas` en SSMS. Verificar el esquema v2 y aplicar en orden [CSV](Respaldo/Migracion_ImportacionVentasCSV.sql), [H01](Respaldo/Migracion_CancelacionVentas.sql) y [H02](Respaldo/Migracion_ReversionesVenta.sql). Con autenticación integrada y permisos de preparación y limpieza, ejecutar `dotnet run --project Pruebas/H01/H01.csproj -c Release -- --sql NOMBRE_INSTANCIA`. Se valida el catálogo y se limpian los productos sintéticos al finalizar. Los casos que requieren un catálogo vacío, archivos o pruebas de índices se reservan para LocalDB temporal.
- **Interfaz**. Antes de abrir la aplicación apuntar la conexión de `ConexionDB.cs` a `MASCOSHOP_Pruebas`. Revisar el diálogo, la salida sin confirmar y el foco en ID producto. Se conserva la configuración normal de conexión.

| Caso | Comprobación |
|---|---|
| T05 | Tres ventas de una unidad con cobros de 90, 90.10 y 90 suman 270.10. Conservar otras cantidades, originales y datos de auditoría. Verificar que SQL impide duplicar una reversión. |
| T06 | Intercalar una venta invalida el aviso. Si falla la reposición, no quedan reversiones. Dos confirmaciones solo reponen una vez. Se simula pérdida del acuse antes y después de un commit real. |
| T07 | Se conserva la fecha al cruzar medianoche, la venta histórica queda fuera de la vista del día y cancelar 11 kg de un bulto de 15 kg repone el granel. |
| T09 | Reponer y reintentar el mismo CSV procesa solo pendientes. Tras cancelar, la misma huella omite la línea cancelada y la vigente. Cambiar un byte genera otra huella. Incluir solo pendientes al corregir el archivo. |
| T23 | Comparar el plan real, lecturas y tiempo del corte con 50,000 ventas sintéticas antes y después de un índice por fecha. Se revierte la transacción de medición. |

La pantalla y la prueba T09 comparten la lectura, validación, bitácora y escritura de filas mediante `GestorLotes.ProcesarContenido`. Se mantienen las pruebas de [H03](CAMBIOS_VENTAS.md) y [H04](ALTA_H04.md).

## Despliegue

Las migraciones H01 y H02 están limitadas a `MASCOSHOP_Pruebas`. El despliegue definitivo requiere una migración de producción revisada y autorizada y actualizar todas las cajas juntas. El código nuevo necesita la vista neta incluso para consultar el corte. Un ejecutable anterior contaría ventas revertidas y podría intentar eliminarlas. No reiniciar la identidad, borrar históricos ni regresar al ejecutable anterior tras una reversión sin conciliar primero.
