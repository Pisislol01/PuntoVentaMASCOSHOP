# MASCOSHOP — Registro de ventas manual y CSV

Base: ZIP PuntoVentaMASCOSHOP-master(1).zip, commit indicado por el archivo original ef3b565caad190bf0bc1a0b5c0e7632f18a87c12.

## Instalación y pruebas

1. Respalda el proyecto y la base de datos. Extrae este ZIP en una carpeta nueva y abre MASCOSHOP.sln en Visual Studio 2022 con .NET 8 y desarrollo de escritorio .NET. Si Windows bloquea los .resx, desbloquea el ZIP antes de extraerlo.
2. En ConexionDB.cs configura tu instancia de SQL Server y selecciona MASCOSHOP_Pruebas para las primeras pruebas. Se conservó la conexión original del ZIP; NO se cambió automáticamente a producción o pruebas.
3. En SSMS selecciona explícitamente la base MASCOSHOP_Pruebas y ejecuta Respaldo/Migracion_ImportacionVentasCSV.sql. Solo agrega una tabla de control; es repetible. La venta manual no requiere esta tabla. El CSV la requiere y, si no existe, se detiene antes de registrar ventas.
4. Restaura paquetes NuGet y recompila la solución. No se agregaron paquetes NuGet: TextFieldParser pertenece al framework .NET.
5. Ejecuta los casos de la sección Pruebas. Solo después de comprobar resultados, respalda producción, ejecuta allí la migración y configura la conexión de producción.

## Formato CSV

```csv
ID,Cantidad,Fecha
100,2,2026-01-01
100,0.50,2026-01-01
101,1.25,01/01/2026
```

IDs y fechas ilustrativos: sustituir por productos reales de la base de pruebas. Separador coma, punto decimal sin miles, fecha yyyy-MM-dd o dd/MM/yyyy. Se admite UTF-8 con/sin BOM y campos entre comillas; se omiten líneas en blanco. No se admiten columnas extra. El encabezado es obligatorio (sin distinción de mayúsculas). Las fechas futuras se rechazan. El archivo completo se lee en memoria para calcular la huella del mismo contenido que se procesa.

Cada venta correcta se confirma por separado. El log se crea antes de iniciar los movimientos y registra línea, estado, comentario, importe y ganancia; se genera con nombre único en la misma carpeta. Una fila rechazada no impide procesar las siguientes si el lector puede continuar. Una comilla sin cerrar puede consumir las líneas posteriores como un campo CSV; se debe corregir el formato del archivo. Ante interrupción de lectura/escritura o conexión, las ventas ya confirmadas permanecen. Reintenta exactamente el mismo archivo para recuperar filas no confirmadas sin repetir las confirmadas.

## Qué cambió

- Principal.cs: tanto venta por cantidad como por importe llaman a GestorVentas. La captura decimal ya no interpreta separadores de miles como cantidades. El modo por importe muestra cantidad e importe definitivos.
- Business/GestorVentas.cs: validaciones compartidas, cálculo monetario, fechas, precios válidos, transacción por venta, reutilización de lógica entre manual y CSV.
- Business/GestorPrecios.cs: redondeo consistente en la vista previa de venta por cantidad.
- Business/GestorInventario.cs y GestorRelacionCroquetaBulto.cs: inventario bloqueado para actualización dentro de la transacción, conversión de tantos bultos completos como se necesiten, prioridad de mayor peso como en el original. Se mantiene el tratamiento del campo Compra como transferencia de inventario entre presentaciones, incluso si Compra del bulto queda negativo; Existencia no puede quedar negativa. No se modifica Compra_ini.
- ConexionDB.cs y ConexionDB.Ventas.cs: consultas parametrizadas, transacción SERIALIZABLE y bloqueo de actualización del inventario. Una sola conexión y transacción para control CSV, precios, conversión, inserción y descuento. Si cualquiera falla, se revierte todo. Se eliminó el antiguo método de inserción de ventas sin transacción, que ya no tenía llamadas.
- Business/GestorLotes.cs: lector CSV del framework, validaciones estrictas, log escapado y contadores correctos; aviso de precios vigentes para ventas históricas.
- Respaldo/Migracion_ImportacionVentasCSV.sql: clave primaria por huella SHA-256 de archivo y número de línea. La marca se confirma junto con la venta; si falla la venta, no se registra la marca.

## Decisiones y limitaciones

- Se conserva DECIMAL(10,2) de las tablas originales: cantidades con más de dos decimales se rechazan (no se truncan); si se desea vender gramos individuales, debe diseñarse una migración coordinada a tres decimales.
- Para cantidad: importe = redondear(cantidad × precio venta); costo = redondear(cantidad × precio compra); ganancia = importe − costo. Redondeo monetario a centavos, puntos medios alejándose de cero. Se permite ganancia negativa si se vende debajo del costo. Se rechaza un importe que redondee a cero.
- Para importe: se conserva el dinero que el operador captura y se redondea la cantidad a dos decimales; se calcula el costo sobre esa cantidad almacenada. Si la cantidad redondea a cero se rechaza. La cantidad efectiva puede diferir de la división exacta; se muestra al operador. Es una decisión de redondeo explícita para preservar el monto cobrado y evitar descuadres con inventario. Si no es aceptable, usar precisión mayor o capturar por cantidad.
- El esquema original no almacena precios históricos. Las ventas anteriores usan el precio vigente al momento de importar y llevan aviso en el log. No importar ventas antiguas cuyo precio o costo haya cambiado sin comprobar esos valores.
- Solo se evita repetir una línea del archivo idéntico (mismos bytes, incluso si cambia su nombre), importado con esta versión. Si se cambia cualquier byte, se ordena o se reexporta, se considera archivo nuevo. No evita duplicados de ventas manuales ni de importaciones anteriores. Dos filas iguales dentro del mismo CSV se consideran dos ventas legítimas. No editar el archivo completo para reintentar solo una fila fallida: corregir y crear un CSV nuevo que contenga exclusivamente las filas pendientes.
- La [corrección H01](CANCELACION_H01.md) conserva las coincidencias del día y la marca de importación. Archiva las filas confirmadas y repone el inventario en una transacción. Antes de probar la cancelación se requiere la migración indicada en esa guía.

## H03 · Entradas manuales de inventario

La entrada suma la cantidad a `Compra` y `Existencia` en un solo `UPDATE` por `ID`. La base usa los saldos vigentes al obtener el bloqueo. La entrada solo modifica esos dos valores y la fecha de modificación. Se mantienen `Compra_ini`, `Venta`, la fecha de alta y la separación entre recibir mercancía y registrar un gasto en caja.

- Las entradas, ventas, conversiones y cancelaciones comparten `EnTransaccionInventario` y la verificación de una sola fila actualizada. Se retiraron los métodos que leían y reemplazaban saldos en conexiones distintas. Para ventas, conversiones y cancelaciones se conserva la lectura con `UPDLOCK, HOLDLOCK` hasta el fin de la transacción.
- Se comprueban el ID, la cantidad positiva y la capacidad de los dos saldos. La entrada manual conserva la escala capturada hasta la suma y SQL Server almacena el resultado en `decimal(10,2)`. Usar hasta dos decimales. Si la conversión deja un incremento de cero o incrementos distintos, se cancela la operación completa. La conversión de bultos puede dejar `Compra` negativa. La existencia resultante debe ser no negativa.
- Se muestra éxito después de confirmar la transacción. Si la respuesta se pierde, verificar el saldo y los demás movimientos antes de repetir. El programa no reenvía la entrada.

**Despliegue.** H03 no agrega objetos ni requiere migración SQL. Actualizar todas las cajas que escriben en la misma base antes de operar en paralelo. Un ejecutable anterior aún puede guardar un saldo desactualizado.

**Bitácora.** Se pospone la bitácora de movimientos. Para prevenir esta carrera basta la actualización atómica. Una bitácora futura permitiría distinguir entradas manuales iguales y conciliar por folio, usuario y fecha. Este cambio no reconstruye movimientos ni corrige descuadres anteriores.

**Pruebas.** En Windows con SQL Server LocalDB, ejecutar `.\Pruebas\H01\ProbarLocalDB.ps1` desde la raíz. El flujo de GitHub Actions utiliza la misma prueba con datos sintéticos en una instancia temporal de `MASCOSHOP_Pruebas`. La preparación incluye las migraciones previas de CSV y H01. Las operaciones concurrentes usan conexiones distintas.

| Caso | Comprobación |
|---|---|
| T04 | Dos intentos de vender la última unidad dejan una venta. El desbordamiento del acumulado revierte venta CSV, apertura de bulto y marca de importación. La misma línea permite un nuevo intento. |
| T06 | Cancelar y recibir a la vez conserva las dos reposiciones. También se ejecutan los casos de concurrencia y reversión de H01. |
| T13 | Con 10 unidades, recibir 5 y vender 1 deja 14. Se comprueban los contadores, dos entradas simultáneas, apertura de bulto, límites, falta de inventario y pérdida del acuse. |

## Pruebas en MASCOSHOP_Pruebas

Antes y después de cada caso consulta `Ventas` e `Inventario` por ID. Registra existencias iniciales y restaura datos de prueba entre casos. Compara una venta manual y una importada a partir de estados iniciales idénticos (no uses el mismo CSV exacto para una venta nueva). No uses datos de producción.

| Caso | Datos / preparación | Resultado esperado |
|---|---|---|
| Venta normal | Existencia 10, precio 90, costo 65, cantidad 2.50 | Total 225.00, ganancia 62.50, existencia 7.50, Venta +2.50 |
| Precio manual | Importe 100, precio 90, costo 65 | Cantidad 1.11, total 100.00, costo 72.15, ganancia 27.85 |
| Inválidas | ID inexistente, cantidad 0, -2, 0.125, fecha futura, precio cero | Rechazo sin cambios |
| Línea incompleta | Fila con 2 columnas entre 2 ventas válidas | Error de esa fila, otras dos guardadas si hay inventario |
| Bultos múltiples | 2 kg disponibles, 3 bultos de 15 kg, venta 20 kg | Se abren 2 bultos; queda 1 bulto y 12 kg, Venta +20 kg |
| Bultos insuficientes | 2 kg, 1 bulto de 15 kg, venta 20 kg | No se registra venta ni se abre bulto; quedan 2 kg y 1 bulto |
| Bulto fraccionario | 0.50 bultos disponibles | No se abre un bulto inexistente |
| Reimportación | Importar exactamente el mismo archivo dos veces | Segunda ejecución omite las filas exitosas; las fallidas se reintentan |
| Filas iguales | Dos filas idénticas en un CSV nuevo | Dos ventas si existe stock suficiente |
| Reintento parcial | Una fila válida y otra sin stock; abastecer y reimportar exactamente el mismo archivo | Se omite la primera; se intenta guardar la segunda |
| Fecha histórica | Fecha pasada con precio vigente conocido | Se conserva fecha solicitada; se advierte uso del precio actual |
| Rollback | En una BD de pruebas, provocar una falla en el UPDATE de inventario durante una venta (p. ej. superar DECIMAL(10,2) de Venta) | No queda venta, no cambia inventario ni marca CSV |

Consultas de verificación (sustituir el ID por uno de pruebas):

```sql
DECLARE @ID int = 100;
SELECT * FROM dbo.Ventas WHERE ID = @ID ORDER BY TimeStampAlta DESC;
SELECT * FROM dbo.Inventario WHERE ID = @ID;
SELECT * FROM dbo.ImportacionVentasCSV ORDER BY FechaRegistro DESC;
```
