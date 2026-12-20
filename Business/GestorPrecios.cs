using MASCOSHOP.DTO;
using MASCOSHOP.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MASCOSHOP.Business
{
    internal class GestorPrecios
    {
        private readonly ConexionDB conexion;
        public GestorPrecios() : this(new ConexionDB()) { }

        internal GestorPrecios(ConexionDB conexion)
        {
            this.conexion = conexion;
        }
        public Precios ObtenerPrecios(int idProducto)
        {
            return conexion.SelectPreciosID2(idProducto);
        }
        public decimal CalcularPrecio(decimal precio, decimal cantidadOPrecio, ModoVenta modo)
        {
            return modo switch
            {
                ModoVenta.Cantidad => CapturaDecimal.Redondear(precio * cantidadOPrecio),
                ModoVenta.Precio => cantidadOPrecio,
                _ => precio
            };
        }
        public void ActualizarPreciosID(Precios precios)
        {
            conexion.UpdatePrecios(new Precios
            {
                ID = precios.ID,
                PrecioCompra = CapturaDecimal.Dinero(precios.PrecioCompra, "Precio de compra"),
                PrecioVenta = CapturaDecimal.Dinero(precios.PrecioVenta, "Precio de venta")
            });
        }
    }
}
