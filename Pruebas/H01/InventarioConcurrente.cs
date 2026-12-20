using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MASCOSHOP.Business;
using MASCOSHOP.DTO;
using static MASCOSHOP.Pruebas.H01.Program;

namespace MASCOSHOP.Pruebas.H01;

internal static partial class Integracion
{
    // Cada operación abre su propia conexión. La barrera evita depender de pausas arbitrarias.
    private static void DosCajas(Action primera, Action segunda)
    {
        using var inicio = new Barrier(2);
        Task Lanzar(Action accion) => Task.Run(() =>
        {
            if (!inicio.SignalAndWait(TimeSpan.FromSeconds(15)))
                throw new TimeoutException("No arrancaron ambas cajas.");
            accion();
        });
        Task.WaitAll(Lanzar(primera), Lanzar(segunda));
    }

    // Reutiliza exclusivamente los dos productos sintéticos y la huella de la prueba H01.
    private static void ProbarInventario(string cadena, int id, byte[] huella, Action<string> ejecutarSql)
    {
        int bulto = id + 1;
        var hoy = DateTime.Today;
        var db = new ConexionDB(cadena);
        var ventas = new GestorVentas(db);
        void Entrada(int producto, decimal cantidad) =>
            new GestorInventario(new ConexionDB(cadena)).AgregarProductoInventario(producto, cantidad);
        Inventario Saldo(int producto) => db.EnTransaccionInventario(tx => db.LeerInventarioVenta(tx, producto));
        int Filas() => ventas.ObtenerVentasPorFecha2(hoy).Count(v => v.ID == id);

        ejecutarSql("""
            UPDATE dbo.Inventario SET Compra_ini = 0, Compra = 1, Venta = 0, Existencia = 1 WHERE ID = @id;
            UPDATE dbo.Inventario SET Compra = 0, Venta = 0, Existencia = 0 WHERE ID = @bulto;
            """);
        int rechazadas = 0;
        void VenderUltima()
        {
            try { new GestorVentas(new ConexionDB(cadena)).ProcesarVenta(id, 1, hoy); }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Inventario insuficiente"))
            {
                Interlocked.Increment(ref rechazadas);
            }
        }
        DosCajas(VenderUltima, VenderUltima);
        Comprobar(rechazadas == 1 && Filas() == 1 && Saldo(id) is { Existencia: 0, Venta: 1 },
            "T04 dos ventas de la última unidad solo confirman una");
        ventas.ConfirmarCancelacion(ventas.PrepararCancelacion(id, 1), MotivoPrueba);

        // El bulto sí se abre antes del fallo. Compra + 15 cabe, pero Venta + 1 no.
        ejecutarSql("""
            UPDATE dbo.Inventario SET Compra_ini = 15, Compra = 99999984.99,
                Venta = 99999999.99, Existencia = 0 WHERE ID = @id;
            UPDATE dbo.Inventario SET Compra = 1, Existencia = 1 WHERE ID = @bulto;
            """);
        Rechazar(() => ventas.ProcesarVenta(id, 1, hoy, huella, 3), "@Venta",
            "T04 desbordamiento del acumulado al vender por CSV");
        Comprobar(Filas() == 0 && Saldo(id) is { Compra: 99999984.99m, Venta: 99999999.99m, Existencia: 0 } &&
            Saldo(bulto) is { Compra: 1, Existencia: 1 }, "T04 rollback de venta, granel y bulto");

        ejecutarSql("""
            UPDATE dbo.Inventario SET Compra_ini = 2, Compra = 8, Venta = 0, Existencia = 10 WHERE ID = @id;
            """);
        // La misma línea CSV tiene que poder reintentarse después del rollback de T04.
        ventas.ProcesarVenta(id, 1, hoy, huella, 3);
        Comprobar(Filas() == 1 && Saldo(id).Existencia == 9, "T04 se reintenta la misma línea CSV tras el rollback");
        ventas.ConfirmarCancelacion(ventas.PrepararCancelacion(id, 1), MotivoPrueba);

        DosCajas(() => Entrada(id, 5), () => ventas.ProcesarVenta(id, 1, hoy));
        Comprobar(Filas() == 1 && Saldo(id) is { CompraIni: 2, Compra: 13, Venta: 1, Existencia: 14 },
            "T13 entrada manual y venta dejan 10 + 5 - 1 = 14");
        var solicitud = ventas.PrepararCancelacion(id, 1);
        DosCajas(() => ventas.ConfirmarCancelacion(solicitud, MotivoPrueba), () => Entrada(id, 2.50m));
        Comprobar(Filas() == 0 && db.CancelacionConfirmada(solicitud) &&
            Saldo(id) is { CompraIni: 2, Compra: 15.50m, Venta: 0, Existencia: 17.50m },
            "T06/T13 entrada y cancelación conservan ambas reposiciones");

        DosCajas(() => Entrada(id, 0.75m), () => Entrada(id, 1.25m));
        Comprobar(Saldo(id) is { CompraIni: 2, Compra: 17.50m, Venta: 0, Existencia: 19.50m },
            "T13 dos entradas simultáneas conservan la suma");
        DosCajas(() => Entrada(bulto, 1), () => ventas.ProcesarVenta(id, 20, hoy));
        Comprobar(Saldo(bulto) is { Compra: 1, Venta: 0, Existencia: 1 } &&
            Saldo(id) is { CompraIni: 2, Compra: 32.50m, Venta: 20, Existencia: 14.50m },
            "T13 una entrada de bulto coincide con la conversión de 15 kg");
        ventas.ConfirmarCancelacion(ventas.PrepararCancelacion(id, 20), MotivoPrueba);

        var sinAcuse = new ConexionSinAcuse(cadena, aplicar: true);
        bool fallo = false;
        try { new GestorInventario(sinAcuse).AgregarProductoInventario(id, 1); }
        catch (TimeoutException) { fallo = true; }
        Comprobar(fallo && sinAcuse.Intentos == 1 && Saldo(id) is { Compra: 33.50m, Existencia: 35.50m },
            "T13 no se reenvía una entrada si se pierde el acuse del commit");

        ejecutarSql("UPDATE dbo.Inventario SET Compra_ini = 3, Compra = -2, Existencia = 1 WHERE ID = @bulto;");
        Entrada(bulto, 0.50m);
        Comprobar(Saldo(bulto) is { CompraIni: 3, Compra: -1.50m, Venta: 0, Existencia: 1.50m },
            "T13 una entrada respeta Compra negativa por apertura de bultos");
        Rechazar(() => Entrada(bulto, 0.001m), "dos decimales", "T13 no se confirma un incremento efectivo de cero");
        Rechazar(() => Entrada(bulto, 0.005m), "dos decimales", "T13 no se admiten incrementos distintos por redondeo");
        Comprobar(Saldo(bulto) is { Compra: -1.50m, Existencia: 1.50m }, "T13 ambos saldos permanecen intactos");
        ejecutarSql("UPDATE dbo.Inventario SET Compra_ini = 0, Compra = 10, Venta = 0, Existencia = 10 WHERE ID = @id;");
        for (int i = 0; i < 100; i++)
        {
            try { Entrada(id, 0.006m); }
            catch (InvalidOperationException ex) when (ex.Message.Contains("dos decimales")) { continue; }
            throw new Exception("Se aceptó un incremento de 0.006.");
        }
        Comprobar(Saldo(id) is { Compra: 10, Existencia: 10, Venta: 0 }, "B01 T22 cien rechazos sin acreditar existencias");
        Entrada(id, 0.01m);
        Comprobar(Saldo(id) is { CompraIni: 0, Compra: 10.01m, Venta: 0, Existencia: 10.01m },
            "B01 T22 solo la entrada exacta cambia ambos saldos en 0.01");

        ejecutarSql("UPDATE dbo.Inventario SET Compra_ini = 0, Compra = 99999999.98, Existencia = 99999999.98 WHERE ID = @id;");
        int fueraDeRango = 0;
        void UltimaCentesima()
        {
            try { Entrada(id, 0.01m); }
            catch (InvalidOperationException ex) when (ex.Message.Contains("No se actualizó"))
            {
                Interlocked.Increment(ref fueraDeRango);
            }
        }
        DosCajas(UltimaCentesima, UltimaCentesima);
        Comprobar(fueraDeRango == 1 && Saldo(id) is { Compra: 99999999.99m, Existencia: 99999999.99m },
            "T13 dos entradas al límite confirman solo la que cabe");

        ejecutarSql("UPDATE dbo.Inventario SET Compra = 99999999.99, Existencia = 1 WHERE ID = @id;");
        Rechazar(() => Entrada(id, 0.01m), "No se actualizó", "T13 límite de Compra");
        Comprobar(Saldo(id) is { Compra: 99999999.99m, Existencia: 1 }, "T13 sin cambio parcial de Existencia");
        ejecutarSql("UPDATE dbo.Inventario SET Compra = 1, Existencia = 99999999.99 WHERE ID = @id;");
        Rechazar(() => Entrada(id, 0.01m), "No se actualizó", "T13 límite de Existencia");
        Comprobar(Saldo(id) is { Compra: 1, Existencia: 99999999.99m }, "T13 sin cambio parcial de Compra");
        ejecutarSql("DELETE dbo.Inventario WHERE ID = @bulto;");
        Rechazar(() => Entrada(bulto, 1), "No se actualizó", "T13 sin inventario no se confirma la entrada");
    }
}
