using System;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MASCOSHOP.Business;
using MASCOSHOP.DTO;
using Microsoft.Data.SqlClient;
using static MASCOSHOP.Pruebas.H01.Program;

namespace MASCOSHOP.Pruebas.H01;

internal static partial class Integracion
{
    // Solo en la instancia LocalDB desechable, tras verificar MASCOSHOP_Pruebas.
    private static void ProbarB01(SqlConnection db, string cadena)
    {
        var conexion = new ConexionDB(cadena);
        var productos = new GestorProductos(conexion);
        var precios = new GestorPrecios(conexion);
        var compras = new GestorCompras(conexion);
        var ajustes = new GestorAjustes(conexion);
        var ventas = new GestorVentas(conexion);
        var hoy = DateTime.Today;
        decimal Saldo(int id) => conexion.EnTransaccionInventario(tx => conexion.LeerInventarioVenta(tx, id)).Existencia;
        decimal Efectivo() => ventas.ObtenerEfectivoReal(ventas.ObtenerTotalVentas(),
            compras.ObtenerTotalCompras(), ajustes.ObtenerTotalAjustes());
        void Cambiar(int id, decimal costo, decimal venta) => precios.ActualizarPreciosID(
            new Precios { ID = id, PrecioCompra = costo, PrecioVenta = venta });
        int Alta(string nombre) => productos.DarDeAlta("B01", "Temporal", nombre, 10, 65, 90);

        int manual = Alta("Manual");
        int csv = Alta("Archivo");
        int granel = Alta("Granel");
        int bulto = Alta("Bulto");

        void Ejecutar(string sql)
        {
            using var cmd = new SqlCommand(sql, db);
            cmd.Parameters.Add("@manual", SqlDbType.Int).Value = manual;
            cmd.Parameters.Add("@csv", SqlDbType.Int).Value = csv;
            cmd.Parameters.Add("@granel", SqlDbType.Int).Value = granel;
            cmd.Parameters.Add("@bulto", SqlDbType.Int).Value = bulto;
            cmd.ExecuteNonQuery();
        }

        void Importar(string filas, int correctas, int rechazadas, string aviso = null)
        {
            byte[] contenido = Encoding.UTF8.GetBytes("\uFEFFID,Cantidad,Fecha\r\n" + filas);
            var resultado = GestorLotes.ProcesarContenido(contenido, Path.GetTempPath(), conexion, () => true);
            try
            {
                using var cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.ImportacionVentasCSV WHERE HuellaArchivo = @huella;", db);
                cmd.Parameters.Add("@huella", SqlDbType.Binary, 32).Value = SHA256.HashData(contenido);
                string log = File.ReadAllText(resultado.RutaLog);
                Comprobar(resultado.Correctas == correctas && resultado.Rechazadas == rechazadas &&
                    resultado.Omitidas == 0 && (int)cmd.ExecuteScalar() == correctas &&
                    (aviso == null || log.Contains(aviso)), $"B01 CSV {correctas} marcas y {rechazadas} rechazos");
                cmd.CommandText = "DELETE dbo.ImportacionVentasCSV WHERE HuellaArchivo = @huella;";
                cmd.ExecuteNonQuery();
            }
            finally { File.Delete(resultado.RutaLog); }
        }

        var anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-ES", false);
            decimal inicial = Efectivo();
            var precioFinal = ConfirmarCaptura.Importe("19.995", "Precio de venta");
            Cambiar(bulto, 1.25m, precioFinal.Valor);
            Rechazar(() => Cambiar(bulto, 100, 0.001m), "cero", "B01 T21 precio que quedaría en cero");
            Rechazar(() => Cambiar(bulto, 100000000m, 12), "rango", "B01 T21 costo fuera de rango");
            Comprobar(precios.ObtenerPrecios(bulto) is { PrecioCompra: 1.25m, PrecioVenta: 20 },
                "B01 T21 precio mostrado igual al persistido, sin cambios por rechazos");

            // La prueba de precisión no cambia la reserva de ID de ajustes (B05).
            Ejecutar("INSERT dbo.Ajustes (ID, Descripcion, Precio_venta, Precio_ganancia, Fecha) VALUES (1, 'B01 base', 0, 0, GETDATE());");
            compras.AgregarNuevaCompra("B01 compra", 19.995m);
            ajustes.AgregarAjuste("B01 ajuste", 1.255m, -1.255m);
            decimal kilos = CapturaDecimal.Leer("1.25", "Kilos");
            new GestorRelacionCroquetaBulto(conexion).AgregarRelacionCroquetasBulto(granel, bulto, kilos);
            Comprobar(compras.ObtenerTotalCompras().Precio == 20m &&
                ajustes.ObtenerTotalAjustes() is { Precio_venta: 1.26m, Precio_ganancia: -1.26m } &&
                Efectivo() == inicial - 20m + 1.26m &&
                conexion.EnTransaccionInventario(tx => conexion.LeerRelacionesVenta(tx, granel)).Single().KilosBultos == 1.25m,
                "B01 T21 compra, ajuste firmado, kilos y efecto exacto en caja");

            decimal antes = Efectivo();
            Rechazar(() => ventas.ProcesarVentaPorPrecio(manual, 10, hoy, 89), "Cambió",
                "B01 T21 no confirmar otra cantidad con un precio distinto del mostrado");
            Rechazar(() => ventas.ProcesarVenta(manual, 1, hoy, precioMostrado: 89), "Cambió",
                "B01 T21 no cobrar un total distinto del mostrado");
            Rechazar(() => ventas.ProcesarVentaPorPrecio(manual, 0.40m, hoy), "positiva",
                "B01 T38 sin cobro cuando la cantidad calculada es cero");
            Comprobar(Saldo(manual) == 10 && Efectivo() == antes, "B01 T21 sin movimientos tras rechazo");

            void PorImporte(decimal cobro, decimal cantidad, decimal margen)
            {
                var venta = ventas.ProcesarVentaPorPrecio(manual, cobro, hoy, 90);
                var grupo = ventas.PrepararCancelacion(manual, cantidad);
                Comprobar(venta.Cantidad == cantidad && venta.Precio == cobro && venta.Ganancia == margen &&
                    grupo.Ventas.Count == 1 && grupo.Importe == cobro && grupo.Ganancia == margen &&
                    Saldo(manual) == 10 - cantidad && Efectivo() == antes + cobro,
                    $"B01 T38 cobro {FormatoNumerico.Moneda(cobro)}, cantidad {FormatoNumerico.Numero(cantidad)}, margen {FormatoNumerico.Moneda(margen)}");
                ventas.ConfirmarCancelacion(grupo, MotivoPrueba);
                Comprobar(Saldo(manual) == 10 && Efectivo() == antes, "B01 T38 cancelación repone cantidad y retira cobro original");
            }
            PorImporte(10, 0.11m, 2.85m);
            PorImporte(100, 1.11m, 27.85m);

            void CompararOrigenes(decimal precio, decimal margen, string unidades)
            {
                Cambiar(manual, 65, precio);
                Cambiar(csv, 65, precio);
                ventas.ProcesarVenta(manual, 2.5m, hoy, precioMostrado: precio);
                Importar($"{csv},{unidades},{hoy:yyyy-MM-dd}\r\n", 1, 0);
                foreach (int id in new[] { manual, csv })
                {
                    var grupo = ventas.PrepararCancelacion(id, 2.5m);
                    Comprobar(grupo.Ventas.Count == 1 && grupo.Importe == 2.5m * precio &&
                        grupo.Ganancia == margen && Saldo(id) == 7.5m, "B01 T49 mismos totales, margen y saldo por cantidad y CSV");
                    ventas.ConfirmarCancelacion(grupo, MotivoPrueba);
                    Comprobar(Saldo(id) == 10, "B01 T49 reposición exacta");
                }
                Comprobar(Efectivo() == antes, "B01 T49 efectivo conciliado al cancelar ambos orígenes");
            }
            CompararOrigenes(90, 62.50m, "2.50");
            CompararOrigenes(60, -12.50m, "2.5");

            Cambiar(csv, 70, 100);
            Importar($"{csv},2,{hoy.AddDays(-1):yyyy-MM-dd}\r\n", 1, 0, "precios vigentes");
            Comprobar(conexion.ConsultarCancelacion(csv, 2, hoy.AddDays(-1)).Single() is { Precio: 200, Ganancia: 60 },
                "B01 T38 la importación histórica conserva la política de precio vigente");
            Importar($"{csv},\"1.25\",{hoy:yyyy-MM-dd}\r\n\r\n{csv},1\r\n{csv},1,{hoy.AddDays(1):yyyy-MM-dd}\r\n" +
                $"{csv},0.006,{hoy:yyyy-MM-dd}\r\n{csv},0.01,{hoy:yyyy-MM-dd}\r\n", 2, 3);
            Importar($"{csv},\"1,25\",{hoy:yyyy-MM-dd}\r\n", 0, 1, "punto decimal");
            Importar($"{csv},\"1.25,{hoy:yyyy-MM-dd}\r\n{csv},2,{hoy:yyyy-MM-dd}\r\n", 0, 1, "sin procesar");
            Comprobar(Saldo(csv) == 6.74m && Efectivo() == antes + 326m &&
                ventas.PrepararCancelacion(csv, 1.25m).Importe == 125m &&
                ventas.PrepararCancelacion(csv, 0.01m).Importe == 1m,
                "B01 T33 BOM, comillas, blanco, fecha futura y escala sin efectos de filas inválidas");
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
            // La suite histórica comprueba sus conteos después de volver al script de LocalDB.
            Ejecutar("""
                BEGIN TRANSACTION;
                DELETE r FROM dbo.ReversionesVenta r JOIN dbo.Ventas v ON v.VentaId = r.VentaId WHERE v.ID IN (@manual, @csv);
                DELETE dbo.Ventas WHERE ID IN (@manual, @csv);
                DELETE dbo.RelacionCroquetaBulto WHERE IDCroqueta = @granel AND IDBulto = @bulto;
                DELETE dbo.Precios WHERE ID IN (@manual, @csv, @granel, @bulto);
                DELETE dbo.Inventario WHERE ID IN (@manual, @csv, @granel, @bulto);
                DELETE dbo.Productos WHERE ID IN (@manual, @csv, @granel, @bulto) AND Categoria = 'B01';
                DELETE dbo.Compras WHERE Descripcion = 'B01 compra';
                DELETE dbo.Ajustes WHERE Descripcion IN ('B01 ajuste','B01 base');
                COMMIT TRANSACTION;
                """);
        }
    }
}
