# MASCOSHOP — Registro de ventas manual y CSV

## Instalación y pruebas

1. Usar el repositorio oficial y el commit correspondiente. Abrir MASCOSHOP.sln en Visual Studio con .NET 8 y desarrollo de escritorio.
2. Verificar que la conexión de ConexionDB.cs apunte a MASCOSHOP_Pruebas antes de abrir la aplicación. Respaldar y cerrar las cajas de prueba.
3. En SSMS seleccionar MASCOSHOP_Pruebas y aplicar en orden las migraciones de CSV, H01 y H02 descritas en la [guía de cancelación](CANCELACION_H01.md). La vista de ventas netas es necesaria para los reportes.
4. Restaurar paquetes y recompilar. Ejecutar las pruebas aquí descritas y las de [alta de productos](ALTA_H04.md). Mantener separada la preparación de producción hasta su autorización.

## B01 · Captura decimal y cantidades

Referencia del 20 de diciembre de 2026. El contenido de `MASCOSHOP-v2` en `9bb5495` coincide con `master` en `a3dfc3e`. Los códigos H01, H05, H09 y H21 de este bloque pertenecen a la auditoría del 20 de diciembre. La carpeta histórica de pruebas conserva su nombre.

### Operación en caja

- **D01.** Escribir siempre punto decimal en caja y CSV, incluso si Windows usa coma. Se acepta `1.25`. Se rechazan `1,25`, `1,000.25`, espacios internos, exponentes y capturas con más de 28 dígitos. Las pantallas muestran un ejemplo y los errores indican el separador. Los importes se presentan con dos decimales.
- **D02.** Se mantienen las centésimas y las fracciones actuales. En el alta la cantidad inicial sigue siendo entera. Cantidad de venta, entrada, cancelación y kilos por bulto deben ser positivos y representables exactamente con dos decimales. Se permite `0.010` porque equivale a `0.01`. Se rechaza `0.006` antes de iniciar la operación.
- **Venta por importe.** Se cobra exactamente el monto tecleado en centavos. El cálculo de cantidad, costo y margen conserva el redondeo original. La pantalla anticipa cantidad y total al capturarlos. Si cambió el precio de venta desde la vista previa, se revierte la operación para que el operador revise la cifra nueva. El CSV sigue usando la tarifa vigente. No se modifican la agrupación de cancelaciones ni las fórmulas de corte.
- **Precios y movimientos de caja.** Se mantiene el redondeo a centavos con puntos medios alejados de cero. Alta y edición utilizan la misma validación. Compra y precios deben quedar positivos. Los ajustes conservan su signo y admiten cero explícito. Se rechaza cualquier importe no nulo que se convertiría en cero y cualquier magnitud superior a `99999999.99`. Antes de guardar, el diálogo muestra el valor efectivo y el original si hubo redondeo. Elegir **No** conserva la captura sin escribir. También se confirma la cantidad de kilos por bulto.

Con precio de venta de $90.00 por kilo y costo de $65.00, estos son los resultados por operación.

| Captura | Cantidad descontada | Efectivo recibido | Ganancia |
|---|---:|---:|---:|
| Por importe de $10.00 | 0.11 kg | $10.00 | $2.85 |
| Por importe de $100.00 | 1.11 kg | $100.00 | $27.85 |
| Por cantidad de 2.50 kg | 2.50 kg | $225.00 | $62.50 |

### Cambios técnicos y verificación

`Business/CapturaDecimal.cs` concentra la lectura, la escala, el rango y el redondeo. `ConfirmarCaptura.cs` prepara el valor que revisa el operador. Los gestores vuelven a validar antes de llamar a SQL. Los parámetros de precios, compras, ajustes, kilos, inventario, ventas y cancelaciones comparten precisión 10 y escala 2. El cambio no necesita migración SQL ni corrige filas históricas. La actualización relativa de inventario conserva la transacción y verifica ambos incrementos contra la cantidad solicitada.

1. Ejecutar `dotnet run --project Pruebas/H01/H01.csproj -c Release` en Windows para las pruebas sin SQL. T02, T03, T04, T09 y parte de T21 cubren el lector, los controles, los gestores y el redondeo.
2. Ejecutar `.\Pruebas\H01\ProbarLocalDB.ps1` con SQL Server LocalDB. El script usa una instancia temporal de `MASCOSHOP_Pruebas`. T15 y T22 prueban concurrencia y cien intentos de 0.006 seguidos de una entrada de 0.01. T21, T33, T38 y T49 verifican persistencia, caja, CSV, márgenes negativos y reposición. Los ajustes usan una fila inicial sintética. El caso de la tabla vacía corresponde a B05.
3. Para la comprobación visual, confirmar la conexión a `MASCOSHOP_Pruebas` antes de abrir la aplicación. Revisar en alta y edición que 19.995 muestre 20.00 y que desistir no escriba. Verificar que el botón de confirmar venta conserve el retorno al ID. Probar los ejemplos de la tabla y conciliar los cobros y sus cancelaciones en el corte.

Para volver a la versión previa, detener las cajas, restaurar el ejecutable anterior y conciliar las operaciones del intervalo. La versión anterior vuelve a admitir entradas ambiguas. No recalcular saldos ni reescribir ventas históricas.

### Formato en pantalla después de B01

La captura conserva el punto decimal sin símbolo de pesos ni separadores de miles. Para un importe de $12,345.60 se escribe `12345.60`. Al mostrarlo, el corte, las consultas y las confirmaciones usan los siguientes formatos con independencia de la configuración de Windows.

| Dato | Ejemplo en pantalla |
|---|---|
| Venta del día, efectivo, precios, compras y ajustes | `$12,345.60` |
| Ganancia negativa | `-$1,234.50` |
| Cantidad, existencia, reposición y kilos por bulto | `1,234.50` |
| Cantidad inicial entera y conteos | `1,234` |
| ID de producto | `12345` |

`FormatoNumerico.cs` centraliza la presentación. `FormatoColumnas.cs` aplica el estilo en WinForms sin convertir a texto el valor decimal de la celda. Si un precio se redondea, la confirmación muestra los decimales originales junto al importe final. La vista previa y el corte usan las mismas fórmulas de B01. No cambian los datos almacenados, los parámetros SQL, los archivos de importación ni las columnas numéricas del log. Esta corrección solo requiere actualizar la aplicación.

`Pruebas/H01/PruebasFormato.cs` comprueba los campos de corte, los precios, los diálogos y las cinco tablas de consulta con datos sintéticos bajo `es-MX` y `es-ES`. Comprueba tanto el texto de las celdas como los valores numéricos originales. Se ejecuta con el mismo proyecto de pruebas de B01.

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
- [H01 y H02](CANCELACION_H01.md) conservan la marca de importación. Al cancelar el grupo del día se registran las reversiones y se repone el inventario en la misma transacción. Los originales se conservan y los reportes usan ventas netas.

## H03 · Entradas manuales de inventario

La entrada suma la cantidad a `Compra` y `Existencia` en un solo `UPDATE` por `ID`. La base usa los saldos vigentes al obtener el bloqueo. La entrada solo modifica esos dos valores y la fecha de modificación. Se mantienen `Compra_ini`, `Venta`, la fecha de alta y la separación entre recibir mercancía y registrar un gasto en caja.

- Las entradas, ventas, conversiones y cancelaciones comparten `EnTransaccionInventario` y la verificación de una sola fila actualizada. Se retiraron los métodos que leían y reemplazaban saldos en conexiones distintas. Para ventas, conversiones y cancelaciones se conserva la lectura con `UPDLOCK, HOLDLOCK` hasta el fin de la transacción.
- Se comprueban el ID, la cantidad positiva y la capacidad de los dos saldos. B01 rechaza en negocio las cantidades que no caben exactamente en dos decimales. El UPDATE exige que tanto el incremento de Compra como el de Existencia coincidan con el parámetro decimal(10,2). La conversión de bultos puede dejar `Compra` negativa. La existencia resultante debe ser no negativa.
- Se muestra éxito después de confirmar la transacción. Si la respuesta se pierde, verificar el saldo y los demás movimientos antes de repetir. El programa no reenvía la entrada.

**Despliegue.** H03 no agrega objetos ni requiere migración SQL. Actualizar todas las cajas que escriben en la misma base antes de operar en paralelo. Un ejecutable anterior aún puede guardar un saldo desactualizado.

**Bitácora.** Se pospone la bitácora de movimientos. Para prevenir esta carrera basta la actualización atómica. Una bitácora futura permitiría distinguir entradas manuales iguales y conciliar por folio, usuario y fecha. Este cambio no reconstruye movimientos ni corrige descuadres anteriores.

**Pruebas.** En Windows con SQL Server LocalDB, ejecutar `.\Pruebas\H01\ProbarLocalDB.ps1` desde la raíz. El flujo de GitHub Actions utiliza la misma prueba con datos sintéticos en una instancia temporal de `MASCOSHOP_Pruebas`. La preparación incluye las migraciones de CSV, H01 y H02. Las operaciones concurrentes usan conexiones distintas.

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
