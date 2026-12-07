using MASCOSHOP.DTO;
using MASCOSHOP.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MASCOSHOP.Business
{
    internal class GestorVentas
    {
        private readonly ConexionDB conexion;
        public GestorVentas()
        {
            conexion = new ConexionDB();
        }
        public Ventas ProcesarVenta(int id, decimal cantidad, DateTime fecha,
            byte[] huellaArchivo = null, long? linea = null)
        {
            ValidarEntrada(id, cantidad, fecha);
            if ((huellaArchivo != null) != linea.HasValue ||
                (huellaArchivo != null && (huellaArchivo.Length != 32 || linea.Value < 1)))
                throw new InvalidOperationException("Identificador de importación inválido.");
            return conexion.EnTransaccionVenta(tx =>
            {
                if (huellaArchivo != null)
                    conexion.ReservarLineaImportacion(tx, huellaArchivo, linea.Value);
                var precios = ObtenerPreciosValidos(tx, id);
                return Registrar(tx, precios, cantidad, fecha.Date);
            });
        }

        public Ventas ProcesarVentaPorPrecio(int id, decimal importe, DateTime fecha)
        {
            ValidarEntrada(id, importe, fecha);
            return conexion.EnTransaccionVenta(tx =>
            {
                var precios = ObtenerPreciosValidos(tx, id);
                // El cliente paga el importe capturado. Se almacena la cantidad
                // representable por el esquema vigente (dos decimales).
                decimal cantidad = Redondear(importe / precios.PrecioVenta);
                ValidarEntrada(id, cantidad, fecha);
                return Registrar(tx, precios, cantidad, fecha.Date, importe);
            });
        }

        internal const decimal MaximoDecimal = 99999999.99m;
        internal static decimal Redondear(decimal valor) =>
            Math.Round(valor, 2, MidpointRounding.AwayFromZero);

        private static void ValidarEntrada(int id, decimal cantidad, DateTime fecha)
        {
            if (id <= 0) throw new InvalidOperationException("El ID debe ser mayor a cero.");
            if (cantidad <= 0 || cantidad > MaximoDecimal)
                throw new InvalidOperationException("La cantidad o importe debe ser positivo y caber en DECIMAL(10,2).");
            if (cantidad != Redondear(cantidad))
                throw new InvalidOperationException("Use como máximo dos decimales.");
            if (fecha.Date > DateTime.Today)
                throw new InvalidOperationException("No se permiten fechas futuras.");
        }

        private Precios ObtenerPreciosValidos(Microsoft.Data.SqlClient.SqlTransaction tx, int id)
        {
            var precios = conexion.LeerPreciosVenta(tx, id);
            if (precios.PrecioVenta <= 0 || precios.PrecioCompra < 0)
                throw new InvalidOperationException("El producto tiene precios inválidos.");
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
        public Ventas ObtenerTotalVentasCancelar(int idProducto, decimal cantidad)
        {
            Ventas ventas = new Ventas()
            {
                ID = idProducto,
                Cantidad = cantidad,
                Fecha = DateTime.Today
            };
            conexion.ObtenerTotalVentasCancelar(ventas);
            return ventas;
        }
        public void EliminarVentasPorIdCantidadFecha(int idProducto, decimal cantidad)
        {
            Ventas ventas = new Ventas()
            {
                ID = idProducto,
                Cantidad = cantidad,
                Fecha = DateTime.Today
            };
            conexion.DeleteVentasPorIdCantidadFecha(ventas);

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
