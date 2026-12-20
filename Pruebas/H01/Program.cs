using System;
using System.Linq;
using System.Windows.Forms;
using MASCOSHOP.Business;
using MASCOSHOP.DTO;

namespace MASCOSHOP.Pruebas.H01;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            ProbarReglas();
            PruebasCaptura.Ejecutar();
            PruebasFormato.Ejecutar();
            if (args is ["--sql", var instancia]) Integracion.Ejecutar(instancia);
            else if (args is ["--localdb-temporal", var temporal]) Integracion.Ejecutar(temporal, true);
            else if (args.Length != 0) throw new ArgumentException("Uso: H01 [--sql instancia]");
            else Console.WriteLine("Solo pruebas locales. Integración SQL pendiente.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    internal static void Comprobar(bool condicion, string caso)
    {
        if (!condicion) throw new Exception("Falló: " + caso);
        Console.WriteLine("OK  " + caso);
    }

    internal static void Rechazar(Action accion, string mensajeEsperado, string caso)
    {
        try { accion(); }
        catch (InvalidOperationException ex) when (ex.Message.Contains(mensajeEsperado))
        {
            Comprobar(true, caso);
            return;
        }
        throw new Exception("Se aceptó una operación inválida: " + caso);
    }

    private static void ProbarReglas()
    {
        // Ningún dato inválido debe intentar abrir siquiera una conexión.
        var entradas = new GestorInventario(new ConexionDB(string.Empty));
        Rechazar(() => entradas.AgregarProductoInventario(0, 1), "ID", "T13 ID inválido");
        Rechazar(() => entradas.AgregarProductoInventario(42, 0), "positiva", "T13 cantidad cero");
        Rechazar(() => entradas.AgregarProductoInventario(42, -1), "positiva", "T13 cantidad negativa");
        Rechazar(() => entradas.AgregarProductoInventario(42, 100000000m), "exceder", "T13 cantidad fuera de rango");

        var productos = new GestorProductos(new ConexionDB(string.Empty));
        int Alta(int cantidad = 1, decimal compra = 1, decimal venta = 2, string nombre = "A") =>
            productos.DarDeAlta("Gato", "Alimento", nombre, cantidad, compra, venta);
        Rechazar(() => Alta(0), "cantidad", "T11 cantidad cero");
        Rechazar(() => Alta(100000000), "cantidad", "T11 cantidad fuera de rango");
        Rechazar(() => Alta(compra: 0.001m), "compra", "T11 compra que quedaría en cero");
        Rechazar(() => Alta(venta: 0.001m), "venta", "T11 venta que quedaría en cero");
        Rechazar(() => Alta(venta: 100000000m), "venta", "T11 precio fuera de rango");
        Rechazar(() => Alta(nombre: new string('a', 256)), "Producto", "T11 nombre largo");
        Rechazar(() => Alta(nombre: "   "), "Producto", "T11 nombre vacío");

        var fecha = new DateTime(2026, 12, 5);
        var alta = fecha.AddHours(23).AddMinutes(59);
        var a = new VentaParaCancelar(1, 42, 1m, 90, 25, fecha, alta, alta);
        var b = a with { VentaId = 2 };
        var c = a with { VentaId = 3, Precio = 64.99m, Ganancia = -0.01m };
        var filas = new[] { a, b, c };
        var s = new CancelacionVenta(filas);
        filas[0] = b;
        s.ValidarCoincidencias(new[] { a, b, c });
        Comprobar(s.Ventas[0] == a && s.CantidadTotal == 3m && s.Importe == 244.99m &&
            s.Ganancia == 49.99m, "T05 copia inmutable, tres ventas e importes originales");
        using var ventana = new ConfirmarCancelacion(s);
        Comprobar(ventana.AcceptButton.DialogResult == DialogResult.No &&
            ventana.CancelButton.DialogResult == DialogResult.No &&
            ventana.Controls.OfType<ListView>().Single().Items.Count == 3,
            "T05 detalle completo y opción predeterminada de desistir");
        var confirmar = ventana.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>()
            .Single(boton => boton.DialogResult == DialogResult.Yes);
        var motivo = ventana.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<TextBox>()).Single();
        motivo.Text = "   ";
        Comprobar(!confirmar.Enabled && motivo.MaxLength == 250, "T05 motivo obligatorio para el grupo completo");
        motivo.Text = "Captura duplicada";
        Comprobar(confirmar.Enabled && ventana.Motivo == motivo.Text, "T05 motivo habilita confirmación explícita");
        var gestor = new GestorVentas(new ConexionDB(string.Empty));
        Rechazar(() => gestor.ConfirmarCancelacion(s, " "), "motivo", "T05 rechaza motivo vacío antes de abrir SQL");
        Rechazar(() => gestor.ConfirmarCancelacion(s, new string('x', 251)), "motivo", "T05 evita recortar el motivo");
        Rechazar(() => new CancelacionVenta(Array.Empty<VentaParaCancelar>()), "No hay ventas", "T05 sin filas");
        void Cambio(string nombre, params VentaParaCancelar[] otras) =>
            Rechazar(() => s.ValidarCoincidencias(otras), "cambiaron", "T06 " + nombre);
        Cambio("venta nueva", a, b, c, a with { VentaId = 4 });
        Cambio("venta retirada", a, c);
        Cambio("reemplazo con totales idénticos", b, c, a with { VentaId = 4 });
        Cambio("importes redistribuidos", a with { Precio = 89 }, b with { Precio = 91 }, c);
        Cambio("margen modificado", a, b, c with { Ganancia = 0 });
        Cambio("otra fecha", a with { Fecha = fecha.AddDays(1) }, b, c);
        var inv = new Inventario { Venta = 3, Existencia = 7, Compra = 10, CompraIni = 2 };
        GestorInventario.ReponerCancelacion(inv, s.CantidadTotal);
        Comprobar(inv.Venta == 0 && inv.Existencia == 10 && inv.Compra == 10 && inv.CompraIni == 2,
            "T06 reposición sin modificar compras");
        Rechazar(() => GestorInventario.ReponerCancelacion(inv, 3), "no cubre", "T06 saldo inconsistente");
        inv.Venta = 1;
        inv.Existencia = CapturaDecimal.MaximoDecimal;
        Rechazar(() => GestorInventario.ReponerCancelacion(inv, 1), "excede", "T06 desbordamiento");
        var incierta = new CancelacionInciertaException(s.Folio, new TimeoutException());
        Comprobar(incierta.Message.Contains(s.Folio.ToString()) && incierta.Message.Contains("No repita"),
            "T06 advertencia con folio ante resultado incierto");
        Comprobar(s.Fecha == fecha && s.Ventas.All(v => v.Fecha == fecha), "T07 fecha de origen fija");
    }
}
