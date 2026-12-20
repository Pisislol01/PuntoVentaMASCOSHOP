using System;
using System.Globalization;
using System.Windows.Forms;
using MASCOSHOP.Business;
using MASCOSHOP.DTO;
using static MASCOSHOP.Business.CapturaDecimal;
using static MASCOSHOP.FormatoNumerico;
using static MASCOSHOP.Pruebas.H01.Program;

namespace MASCOSHOP.Pruebas.H01;

internal static class PruebasCaptura
{
    internal static void Ejecutar()
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            foreach (string idioma in new[] { "es-MX", "es-ES" })
            {
                CultureInfo.CurrentCulture = new CultureInfo(idioma, false);
                Comprobar(Leer(" 1.25 ", "Cantidad") == 1.25m && Moneda(1.25m) == "$1.25",
                    $"B01 T03 {idioma} siempre usa punto");
                foreach (string texto in new[] { "1,25", "1,250.00", "1.250,00", "1 250", "1e2", "1.2.3", "1\0",
                    "1.0000000000000000000000000000001", "" })
                    Rechazar(() => Leer(texto, "Cantidad"), "punto decimal", $"B01 T03 {idioma} formato inválido");
                Comprobar(Moneda(1234567.80m) == "$1,234,567.80", $"Formato {idioma} miles y centavos en importes");
                var precio = ConfirmarCaptura.Importe("19.995", "Precio de venta");
                Comprobar(precio.Valor == 20 && precio.Detalle.Contains("$20.00") && precio.Detalle.Contains("19.995"),
                    $"B01 T21 {idioma} se ven el original y el precio efectivo");
                Rechazar(() => ConfirmarCaptura.Importe("1,25", "Importe"), "punto", $"B01 T03 {idioma} coma en importe");
                Rechazar(() => ConfirmarCaptura.Importe("1,25", "Ajuste", true), "punto", $"B01 T03 {idioma} coma en ajuste");
            }
        }
        finally { CultureInfo.CurrentCulture = anterior; }

        // Construir los controles sin abrir ni cargar los formularios, sin acceder a la base de caja.
        void Campos(Form formulario, params string[] nombres)
        {
            using (formulario)
            {
                foreach (string nombre in nombres)
                {
                    var campo = (TextBox)formulario.Controls.Find(nombre, true)[0];
                    Comprobar(campo.MaxLength >= 30 && campo.PlaceholderText.Contains("1.25"),
                        $"B01 T21 {formulario.Name}.{nombre} admite el texto completo y muestra el separador");
                }
            }
        }
        Campos(new Principal(), "textBox3");
        Campos(new AgregarProductoNuevo(), "textBox5", "textBox6");
        Campos(new ActualizaPrecios(), "textBox5", "textBox6");
        Campos(new AgregarCompras(), "textBox2");
        Campos(new AgregarAjuste(), "textBox2", "textBox3");
        Campos(new RelCroquetasBulto(), "tbKilosBulto");

        var db = new ConexionDB(string.Empty);
        var precios = new GestorPrecios(db);
        var ventas = new GestorVentas(db);
        void Editar(decimal compra, decimal venta) =>
            precios.ActualizarPreciosID(new Precios { ID = 1, PrecioCompra = compra, PrecioVenta = venta });

        Rechazar(() => Editar(1, 0.001m), "cero", "B01 T04 edición de venta subcentavo");
        Rechazar(() => Editar(0.001m, 1), "cero", "B01 T04 edición de costo subcentavo");
        Rechazar(() => Editar(1, 99999999.991m), "rango", "B01 T04 fuera de rango antes de redondear");
        Rechazar(() => new GestorCompras(db).AgregarNuevaCompra("Prueba", 0.001m), "cero", "B01 T04 compra subcentavo");
        Rechazar(() => new GestorAjustes(db).AgregarAjuste("Prueba", 0, -0.001m), "cero", "B01 T04 ajuste subcentavo");
        Rechazar(() => new GestorRelacionCroquetaBulto(db).AgregarRelacionCroquetasBulto(1, 2, 0.006m),
            "dos decimales", "B01 T21 kilos sin redondeo");
        Rechazar(() => new GestorInventario(db).AgregarProductoInventario(1, 0.006m),
            "dos decimales", "B01 T22 rechazo antes de conectar");
        Rechazar(() => ventas.PrepararCancelacion(1, 0.006m), "dos decimales", "B01 T21 cancelación exacta");
        Rechazar(() => ventas.ProcesarVentaPorPrecio(1, 10.001m, DateTime.Today), "dos decimales", "B01 T09 cobro exacto");
        foreach (decimal cantidad in new[] { 0, -1, 0.125m, 100000000m })
            Rechazar(() => ventas.ProcesarVenta(1, cantidad, DateTime.Today), "Cantidad", $"B01 T09 venta inválida {cantidad}");

        Comprobar(Cantidad(0.010m) == 0.01m && Cantidad(MaximoDecimal) == MaximoDecimal &&
            Dinero(19.995m, "Precio") == 20 && Dinero(-1.005m, "Ajuste", true) == -1.01m &&
            Dinero(0, "Ajuste", true) == 0, "B01 T09 centavos, máximos y signos de ajustes");
        Comprobar(GestorVentas.CantidadPorImporte(10, 90) == 0.11m &&
            GestorVentas.CantidadPorImporte(100, 90) == 1.11m &&
            GestorVentas.CantidadPorImporte(10, 16) == 0.63m, "B01 T38 cantidades por importe y punto medio");
        Rechazar(() => GestorVentas.CantidadPorImporte(0.40m, 90), "positiva", "B01 T38 cantidad calculada cero");
    }
}
