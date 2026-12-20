using System;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using MASCOSHOP.DTO;
using static MASCOSHOP.Pruebas.H01.Program;

namespace MASCOSHOP.Pruebas.H01;

// Instanciar los controles sin abrir la caja ni consultar la base configurada.
internal static class PruebasFormato
{
    internal static void Ejecutar()
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            foreach (string idioma in new[] { "es-MX", "es-ES" })
            {
                CultureInfo.CurrentCulture = new CultureInfo(idioma, false);
                ProbarPantallas(idioma);
            }
        }
        finally { CultureInfo.CurrentCulture = anterior; }
    }

    private static void ProbarPantallas(string idioma)
    {
        void Verificar(bool ok, string caso) => Comprobar(ok, $"Formato {idioma} {caso}");
        using var caja = new Principal();
        caja.MostrarCorte(1234567.8m, 45000m, -1200.5m);
        Verificar(caja.Controls["textBox4"].Text == "$1,234,567.80" &&
            caja.Controls["textBox5"].Text == "$45,000.00" && caja.Controls["textBox6"].Text == "-$1,200.50",
            "corte con ventas, efectivo y ganancia negativa");
        caja.MostrarCorte(0, 0, 0);
        Verificar(new[] { "textBox4", "textBox5", "textBox6" }.All(n => caja.Controls[n].Text == "$0.00"),
            "corte en ceros");

        using var precios = new ActualizaPrecios();
        precios.Controls["textBox5"].Text = "1234.50";
        precios.MostrarPrecios(new Precios { PrecioCompra = 1050, PrecioVenta = 99999999.99m });
        Verificar(precios.Controls["textBox3"].Text == "$1,050.00" &&
            precios.Controls["textBox4"].Text == "$99,999,999.99" && precios.Controls["textBox5"].Text == "1234.50",
            "precios actuales en pesos sin modificar la captura");
        var importe = ConfirmarCaptura.Importe("1234.995", "Precio");
        Verificar(importe.Valor == 1235 && importe.Detalle.Contains("$1,235.00") &&
            importe.Detalle.Contains("$1,234.995"), "confirmación distingue el original del precio final");
        Verificar(FormatoNumerico.Entero(12345) == "12,345", "conteos sin centavos");

        // Validar el texto que entrega WinForms y, por separado, el objeto numérico subyacente.
        void Fila(Form formulario, object[] valores, params string[] esperados)
        {
            var tabla = formulario.Controls.OfType<DataGridView>().Single();
            var fila = tabla.Rows[tabla.Rows.Add(valores)];
            Verificar(esperados.Length == fila.Cells.Count && fila.Cells.Cast<DataGridViewCell>().All(c =>
                Equals(c.Value, valores[c.ColumnIndex]) && Equals(c.FormattedValue, esperados[c.ColumnIndex]) &&
                (c.Value is not decimal || c.InheritedStyle.Alignment == DataGridViewContentAlignment.MiddleRight)),
                $"{formulario.GetType().Name} {valores[1]} conserva valores, ID y formatos");
        }

        using var ventas = new BuscarVentas();
        Fila(ventas, [12345, "Croquetas", 1000.5m, 12000m, -1234.5m, "2026-12-20"],
            "12345", "Croquetas", "1,000.50", "$12,000.00", "-$1,234.50", "2026-12-20");
        Fila(ventas, ["", "TOTAL:", 2468m, 123456789.05m, 0m, ""],
            "", "TOTAL:", "2,468.00", "$123,456,789.05", "$0.00", "");
        using var productos = new BuscarProducto();
        Fila(productos, [12345, "Perro", "Alimento", "Bulto", 2300.1m, 1234m],
            "12345", "Perro", "Alimento", "Bulto", "$2,300.10", "1,234.00");
        using var compras = new AgregarCompras();
        Fila(compras, [23456, "Compra", 7500.25m, "2026-12-20"], "23456", "Compra", "$7,500.25", "2026-12-20");
        using var ajustes = new AgregarAjuste();
        Fila(ajustes, [23456, "Ajuste", -1200m, 0m, "2026-12-20"],
            "23456", "Ajuste", "-$1,200.00", "$0.00", "2026-12-20");
        using var relaciones = new RelCroquetasBulto();
        Fila(relaciones, [12345, "Granel", 23456, "Bulto", 1234.05m], "12345", "Granel", "23456", "Bulto", "1,234.05");

        var fecha = new DateTime(2026, 12, 20);
        var venta = new VentaParaCancelar(12345, 23456, 1000m, 3575m, -1250m, fecha, fecha, fecha);
        using var dialogo = new ConfirmarCancelacion(new CancelacionVenta([venta, venta with { VentaId = 12346 }]));
        var resumen = dialogo.Controls.OfType<Label>().Single().Text;
        var detalle = dialogo.Controls.OfType<ListView>().Single().Items[0].SubItems;
        Verificar(resumen.Contains("2,000.00") && resumen.Contains("$7,150.00") && resumen.Contains("-$2,500.00") &&
            detalle[0].Text == "12345" && detalle[2].Text == "1,000.00" && detalle[3].Text == "$3,575.00" &&
            detalle[4].Text == "-$1,250.00", "resumen y detalle de la cancelación");
    }
}
