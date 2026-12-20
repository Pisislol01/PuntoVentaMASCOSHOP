using MASCOSHOP.DTO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MASCOSHOP.Business
{
    internal class GestorAjustes
    {

        private readonly ConexionDB conexion;
        public GestorAjustes() : this(new ConexionDB()) { }

        internal GestorAjustes(ConexionDB conexion)
        {
            this.conexion = conexion;
        }

        public Ajustes ObtenerAjustesPorFecha(DateTime fecha)
        {
            return conexion.SelectAjustesPorFecha(fecha);

        }
        public Ajustes ObtenerTotalAjustes()
        {
            return conexion.SelectTotalAjustes();
        }
        public void AgregarAjuste(string descripcion, decimal precioVenta, decimal precioGanancia)
        {
            precioVenta = CapturaDecimal.Dinero(precioVenta, "Ajuste de venta", esAjuste: true);
            precioGanancia = CapturaDecimal.Dinero(precioGanancia, "Ajuste de ganancia", esAjuste: true);
            var nuevoAjuste = new Ajustes()
            {
                ID = conexion.SelectIdMaxAjuste() + 1,
                Descripcion = descripcion,
                Precio_venta = precioVenta,
                Precio_ganancia = precioGanancia,
                Fecha = DateTime.Now
            };
            conexion.InsertAjuste(nuevoAjuste);
        }
        public List<Ajustes> ObtenerAjustes()
        {
            return conexion.ObtenerAjustes();
        }
    }

}
