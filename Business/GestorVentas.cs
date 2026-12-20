using MASCOSHOP.DTO;
using static MASCOSHOP.Business.CapturaDecimal;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace MASCOSHOP.Business
{
    internal class GestorVentas
    {
        private readonly ConexionDB conexion;
        public GestorVentas() : this(new ConexionDB()) { }

        internal GestorVentas(ConexionDB conexion)
        {
            this.conexion = conexion;
        }
        public Ventas ProcesarVenta(int id, decimal cantidad, DateTime fecha,
            byte[] huellaArchivo = null, long? linea = null, decimal? precioMostrado = null)
        {
            ValidarEntrada(id, cantidad, fecha);
            if ((huellaArchivo != null) != linea.HasValue ||
                (huellaArchivo != null && (huellaArchivo.Length != 32 || linea.Value < 1)))
                throw new InvalidOperationException("Identificador de importación inválido.");
            return conexion.EnTransaccionInventario(tx =>
            {
                if (huellaArchivo != null)
                    conexion.ReservarLineaImportacion(tx, huellaArchivo, linea.Value);
                var precios = ObtenerPreciosValidos(tx, id, precioMostrado);
                return Registrar(tx, precios, cantidad, fecha.Date);
            });
        }

        public Ventas ProcesarVentaPorPrecio(int id, decimal importe, DateTime fecha, decimal? precioMostrado = null)
        {
            ValidarEntrada(id, importe, fecha);
            return conexion.EnTransaccionInventario(tx =>
            {
                var precios = ObtenerPreciosValidos(tx, id, precioMostrado);
                // El cliente paga el importe capturado. Se almacena la cantidad
                // representable por el esquema vigente (dos decimales).
                decimal cantidad = CantidadPorImporte(importe, precios.PrecioVenta);
                return Registrar(tx, precios, cantidad, fecha.Date, importe);
            });
        }

        internal static decimal CantidadPorImporte(decimal importe, decimal precioVenta)
        {
            if (precioVenta <= 0) throw new InvalidOperationException("Precio de venta inválido.");
            return Cantidad(Redondear(importe / precioVenta), "Cantidad resultante");
        }

        private static void ValidarEntrada(int id, decimal cantidad, DateTime fecha)
        {
            ValidarProductoYCantidad(id, cantidad);
            if (fecha.Date > DateTime.Today)
                throw new InvalidOperationException("No se permiten fechas futuras.");
        }

        private static void ValidarProductoYCantidad(int id, decimal cantidad)
        {
            if (id <= 0) throw new InvalidOperationException("El ID debe ser mayor a cero.");
            Cantidad(cantidad);
        }

        private Precios ObtenerPreciosValidos(Microsoft.Data.SqlClient.SqlTransaction tx, int id, decimal? precioMostrado)
        {
            var precios = conexion.LeerPreciosVenta(tx, id);
            if (precios.PrecioVenta <= 0 || precios.PrecioCompra < 0)
                throw new InvalidOperationException("El producto tiene precios inválidos.");
            if (precioMostrado.HasValue && precios.PrecioVenta != precioMostrado.Value)
                throw new InvalidOperationException("Cambió el precio de venta. Revise el nuevo total y la cantidad antes de vender.");
            return precios;
        }

        private Ventas Registrar(Microsoft.Data.SqlClient.SqlTransaction tx, Precios precios,
            decimal cantidad, DateTime fecha, decimal? importe = null)
        {
            decimal total = importe ?? Redondear(cantidad * precios.PrecioVenta);
            decimal costo = Redondear(cantidad * precios.PrecioCompra);
            decimal ganancia = total - costo;
            if (total <= 0 || total > MaximoDecimal || Math.Abs(ganancia) > MaximoDecimal)
                throw new InvalidOperationException("Importe o ganancia fuera del rango permitido.");
            var gestorInv = new GestorInventario();
            var inventario = gestorInv.AsegurarInventarioDisponible(conexion, tx, precios.ID, cantidad);
            var venta = new Ventas { ID = precios.ID, Cantidad = cantidad,
                Precio = total, Ganancia = ganancia, Fecha = fecha };
            conexion.InsertarVentaTransaccional(tx, venta);
            gestorInv.ActualizarInventarioVenta(conexion, tx, inventario, cantidad);
            return venta;
        }
        public CancelacionVenta PrepararCancelacion(int idProducto, decimal cantidad)
        {
            var fecha = DateTime.Today;
            ValidarProductoYCantidad(idProducto, cantidad);
            return new CancelacionVenta(conexion.ConsultarCancelacion(idProducto, cantidad, fecha));
        }

        internal static bool MotivoValido(string motivo) =>
            !string.IsNullOrWhiteSpace(motivo) && motivo.Length <= 250;

        public void ConfirmarCancelacion(CancelacionVenta solicitud, string motivo)
        {
            if (!MotivoValido(motivo))
                throw new InvalidOperationException("Indique el motivo de cancelación (máximo 250 caracteres).");
            using var identidad = WindowsIdentity.GetCurrent();
            string operador = identidad.Name;
            if (string.IsNullOrWhiteSpace(operador) || operador.Length > 256)
                throw new InvalidOperationException("No se pudo identificar la cuenta de Windows del operador.");

            // El diálogo ya se cerró. Mismo orden de bloqueo que una venta normal.
            try
            {
                conexion.EnTransaccionInventario(tx =>
                {
                    var inventario = conexion.LeerInventarioVenta(tx, solicitud.IdProducto);
                    var actuales = conexion.ConsultarCancelacion(solicitud.IdProducto,
                        solicitud.CantidadUnitaria, solicitud.Fecha, tx);
                    solicitud.ValidarCoincidencias(actuales);

                    var revertidas = conexion.RegistrarReversiones(tx, solicitud, motivo.Trim(), operador);
                    solicitud.ValidarCoincidencias(revertidas);
                    GestorInventario.ReponerCancelacion(inventario, revertidas.Sum(v => v.Cantidad));
                    conexion.GuardarInventarioVenta(tx, inventario);
                    return solicitud.Folio;
                }, solicitud.Folio);
            }
            catch (CancelacionInciertaException)
            {
                // Solo lectura, en otra conexión. Nunca reenviar la escritura tras perder el acuse.
                if (!conexion.CancelacionConfirmada(solicitud)) throw;
            }
        }

        public Ventas ObtenerVentasPorFecha(DateTime fecha)
        {
            return conexion.SelectVentasTotalFecha(fecha);

        }
        public decimal ObtenerGananciaTotal(Ventas venta, Ajustes ajuste)
        {
            return (venta.Ganancia) + (ajuste.Precio_ganancia);
        }
        public Ventas ObtenerTotalVentas()
        {
            return conexion.SelectTotalVentas();
        }
        public decimal ObtenerEfectivoReal(Ventas ventas, Compras compras, Ajustes ajustes)
        {
            return (ventas.Precio + ajustes.Precio_venta - compras.Precio);
        }
        public List<VentasProductos> ObtenerVentasPorFecha2(DateTime fecha)
        {
            return conexion.SelectVentasPorFecha(fecha);
        }
    }
}
