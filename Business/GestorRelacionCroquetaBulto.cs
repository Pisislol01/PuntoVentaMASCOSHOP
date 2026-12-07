using MASCOSHOP.DTO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MASCOSHOP.Business
{
    internal class GestorRelacionCroquetaBulto
    {
        private readonly ConexionDB conexion;
        public GestorRelacionCroquetaBulto()
        {
            conexion = new ConexionDB();
        }
        public void ConvertirBultoACroquetas(ConexionDB db,
            Microsoft.Data.SqlClient.SqlTransaction tx, Inventario croqueta, decimal cantidad)
        {
            // Conserva la prioridad original: primero los bultos de mayor peso.
            foreach (var relacion in db.LeerRelacionesVenta(tx, croqueta.ID))
            {
                if (croqueta.Existencia >= cantidad) break;
                if (relacion.IDBulto == croqueta.ID || relacion.KilosBultos <= 0)
                    throw new InvalidOperationException("Relación croqueta-bulto inválida.");
                var bulto = db.LeerInventarioVenta(tx, relacion.IDBulto);
                if (bulto.Existencia < 0)
                    throw new InvalidOperationException("El inventario del bulto tiene existencia negativa.");
                decimal disponibles = Math.Floor(bulto.Existencia);
                decimal necesarios = Math.Ceiling((cantidad - croqueta.Existencia) / relacion.KilosBultos);
                decimal abrir = Math.Min(disponibles, necesarios);
                if (abrir == 0) continue;
                decimal kilos = abrir * relacion.KilosBultos;
                bulto.Compra -= abrir;
                bulto.Existencia -= abrir;
                db.GuardarInventarioVenta(tx, bulto);
                croqueta.Compra += kilos;
                croqueta.Existencia += kilos;
            }
            // Si no alcanza, GestorInventario lanza y revierte también los bultos.
            // La croqueta se guarda una sola vez al descontar la venta.
        }
        public void AgregarRelacionCroquetasBulto(int iDCroqueta, int idBulto, decimal kilosBulto)
        {
            if (iDCroqueta == idBulto)
            {
                throw new InvalidOperationException("No se puede relacionar un producto con sí mismo.");
            }
            if (kilosBulto <= 0 || kilosBulto > GestorVentas.MaximoDecimal || kilosBulto != GestorVentas.Redondear(kilosBulto))
                throw new InvalidOperationException("Los kilos por bulto deben ser positivos y tener máximo dos decimales.");
            var relacion = new RelacionCroquetaBulto
            {
                IDCroqueta = iDCroqueta,
                IDBulto = idBulto,
                KilosBultos = kilosBulto
            };
            if (conexion.SelectRelacionCroquetaBulto(relacion) >= 1)
            {
                throw new InvalidOperationException("La relación de croquetas vs bulto ya existe.");
            }
            conexion.InsertRelacionCroquetaBulto(relacion);
        }
        public List<RelacionCroquetaBultoDTO> ObtenerTotalRelaciones()
        {
            return conexion.SelectTotalRelacionCroquetaBulto();
        }
    }
}
