using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

namespace MASCOSHOP.Business
{
    internal class GestorLotes
    {
        public void ProcesarArchivoEntrada(OpenFileDialog ofd)
        {
            var resultado = ProcesarContenido(File.ReadAllBytes(ofd.FileName), Path.GetDirectoryName(ofd.FileName),
                new ConexionDB(), () => MessageBox.Show("Se usarán los precios vigentes, incluso para fechas anteriores. " +
                    "Las ventas válidas se guardarán individualmente. ¿Continuar?", "Importar ventas",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes);
            if (resultado == null) return;
            MessageBox.Show($"Importación finalizada.\nProcesadas: {resultado.Correctas + resultado.Rechazadas + resultado.Omitidas}\n" +
                $"Registradas: {resultado.Correctas}\nRechazadas o por revisar: {resultado.Rechazadas}\n" +
                $"Ya importadas: {resultado.Omitidas}\n\nLog: {resultado.RutaLog}", "Resultado");
        }

        internal sealed record Resultado(int Correctas, int Rechazadas, int Omitidas, string RutaLog);

        internal static Resultado ProcesarContenido(byte[] contenido, string directorio, ConexionDB conexion,
            Func<bool> confirmar)
        {
            byte[] huella = SHA256.HashData(contenido);
            using var parser = new TextFieldParser(new MemoryStream(contenido), new UTF8Encoding(false, true), true);
            parser.TextFieldType = FieldType.Delimited;
            parser.SetDelimiters(",");
            parser.HasFieldsEnclosedInQuotes = true;
            parser.TrimWhiteSpace = true;

            string[] encabezado = parser.ReadFields();
            if (encabezado == null || !encabezado.SequenceEqual(new[] { "ID", "Cantidad", "Fecha" }, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("Encabezado requerido: ID,Cantidad,Fecha");
            if (parser.EndOfData) throw new InvalidOperationException("El CSV no contiene ventas.");

            if (!confirmar()) return null;

            conexion.VerificarSoporteImportacion();
            string rutaLog = Path.Combine(directorio,
                $"resultado_importacion_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.csv");
            int correctas = 0, rechazadas = 0, omitidas = 0;
            var gestor = new GestorVentas(conexion);
            // Se crea el log antes de tocar el inventario. AutoFlush conserva los resultados parciales.
            using var log = new StreamWriter(new FileStream(rutaLog, FileMode.CreateNew), new UTF8Encoding(true));
            log.AutoFlush = true;
            log.WriteLine("ID,Cantidad,Fecha,Comentario,Linea,Estado,Importe,Ganancia");
            while (!parser.EndOfData)
            {
                long linea = parser.LineNumber;
                string[] datos = Array.Empty<string>();
                string estado, comentario, importe = "", ganancia = "";
                try
                {
                    datos = parser.ReadFields() ?? Array.Empty<string>();
                    if (datos.Length != 3) throw new InvalidOperationException("Se requieren exactamente tres columnas.");
                    if (!int.TryParse(datos[0], NumberStyles.None, CultureInfo.InvariantCulture, out int id) || id <= 0)
                        throw new InvalidOperationException("ID inválido; debe ser un entero positivo.");
                    // Sin separadores de miles. Punto decimal, independiente de Windows.
                    if (!decimal.TryParse(datos[1], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out decimal cantidad))
                        throw new InvalidOperationException("Cantidad inválida; use punto decimal (ej. 1.25).");
                    if (!DateTime.TryParseExact(datos[2], new[] { "yyyy-MM-dd", "d/M/yyyy", "dd/MM/yyyy" },
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime fecha))
                        throw new InvalidOperationException("Fecha inválida; use yyyy-MM-dd o dd/MM/yyyy.");
                    var venta = gestor.ProcesarVenta(id, cantidad, fecha, huella, linea);
                    importe = venta.Precio.ToString("0.00", CultureInfo.InvariantCulture);
                    ganancia = venta.Ganancia.ToString("0.00", CultureInfo.InvariantCulture);
                    estado = "OK";
                    comentario = fecha.Date < DateTime.Today ? "Registrada con precios vigentes (fecha histórica)." : "Venta registrada.";
                    correctas++;
                }
                catch (VentaYaImportadaException ex)
                {
                    estado = "OMITIDA"; comentario = ex.Message; omitidas++;
                }
                catch (MalformedLineException ex)
                {
                    estado = "ERROR"; comentario = "Formato CSV incorrecto: " + ex.Message; rechazadas++;
                }
                catch (InvalidOperationException ex)
                {
                    estado = "ERROR"; comentario = ex.Message; rechazadas++;
                }
                catch (Microsoft.Data.SqlClient.SqlException ex)
                {
                    // Una desconexión durante COMMIT puede dejar el resultado incierto.
                    // Reintentar el mismo archivo es seguro por la huella registrada en la transacción.
                    estado = "REVISAR"; comentario = "Error SQL. Reintente el mismo archivo para verificar: " + ex.Message; rechazadas++;
                }
                // Los errores inesperados de lectura/escritura se propagan: no fingir que se terminó.
                log.WriteLine(string.Join(",", new[] {
                    Campo(datos.ElementAtOrDefault(0)), Campo(datos.ElementAtOrDefault(1)), Campo(datos.ElementAtOrDefault(2)),
                    Campo(comentario), linea.ToString(CultureInfo.InvariantCulture), estado, importe, ganancia }));
            }
            return new Resultado(correctas, rechazadas, omitidas, rutaLog);
        }

        private static string Campo(string valor)
        {
            valor = valor ?? "";
            // Evita que texto no confiable del CSV/log se interprete como fórmula en Excel.
            if (valor.Length > 0 && "=+-@\t\r\n".IndexOf(valor[0]) >= 0) valor = "'" + valor;
            return "\"" + valor.Replace("\"", "\"\"") + "\"";
        }
    }
}
