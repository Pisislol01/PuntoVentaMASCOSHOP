using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.Data.SqlClient;
using MASCOSHOP.DTO;

namespace MASCOSHOP
{
    partial class ConexionDB
    {
        private const string ColumnasVenta = """
            VentaId, ID, Cantidad, Precio, Ganancia, Fecha, TimeStampAlta, TimeStampUltimaModificacion
            """;

        private const string VentasPorFolio = $"""
            SELECT {ColumnasVenta} FROM dbo.Ventas
            WHERE VentaId IN (SELECT VentaId FROM dbo.ReversionesVenta WHERE Folio = @Folio)
            ORDER BY VentaId;
            """;

        internal List<VentaParaCancelar> ConsultarCancelacion(int id, decimal cantidad,
            DateTime fecha, SqlTransaction tx = null)
        {
            // La vista previa libera la conexión antes de pedir confirmación al operador.
            using var lectura = tx == null ? new SqlConnection(cn.ConnectionString) : null;
            lectura?.Open();
            string bloqueo = tx == null ? "" : "WITH (UPDLOCK, HOLDLOCK)";
            using var cmd = new SqlCommand($"""
                SELECT {ColumnasVenta} FROM dbo.VentasNetas {bloqueo}
                WHERE ID = @ID AND Fecha = @Fecha AND Cantidad = @Cantidad
                ORDER BY VentaId;
                """, tx?.Connection ?? lectura, tx);
            cmd.Parameters.Add("@ID", SqlDbType.Int).Value = id;
            cmd.Parameters.Add("@Fecha", SqlDbType.Date).Value = fecha;
            ParametroDecimal(cmd, "@Cantidad", cantidad);
            try
            {
                return LeerFilasCancelacion(cmd);
            }
            catch (SqlException ex) when (ex.Number == 207 || ex.Number == 208)
            {
                throw new InvalidOperationException(
                    "Verifique el esquema y la migración Respaldo/Migracion_ReversionesVenta.sql.", ex);
            }
        }

        internal List<VentaParaCancelar> RegistrarReversiones(SqlTransaction tx, CancelacionVenta solicitud,
            string motivo, string operador)
        {
            // El TVP contiene exactamente las claves revalidadas bajo bloqueo.
            using var claves = new DataTable();
            claves.Columns.Add("VentaId", typeof(long));
            foreach (var venta in solicitud.Ventas) claves.Rows.Add(venta.VentaId);

            using var cmd = ComandoVenta(tx, $"""
                DECLARE @ahora datetime2(3) = SYSDATETIME();
                INSERT dbo.ReversionesVenta (VentaId, Folio, Motivo, Operador, FechaCancelacion)
                SELECT VentaId, @Folio, @Motivo, @Operador, @ahora FROM @Claves;

                {VentasPorFolio}
                """);
            cmd.Parameters.Add("@Motivo", SqlDbType.NVarChar, 250).Value = motivo;
            cmd.Parameters.Add("@Operador", SqlDbType.NVarChar, 256).Value = operador;
            var p = cmd.Parameters.Add("@Claves", SqlDbType.Structured);
            p.TypeName = "dbo.IdsVentaCancelacion";
            p.Value = claves;
            cmd.Parameters.Add("@Folio", SqlDbType.UniqueIdentifier).Value = solicitud.Folio;
            return LeerFilasCancelacion(cmd);
        }

        internal bool CancelacionConfirmada(CancelacionVenta solicitud)
        {
            try
            {
                using var db = new SqlConnection(cn.ConnectionString);
                db.Open();
                using var cmd = new SqlCommand(VentasPorFolio, db);
                cmd.Parameters.Add("@Folio", SqlDbType.UniqueIdentifier).Value = solicitud.Folio;
                return solicitud.Ventas.SequenceEqual(LeerFilasCancelacion(cmd));
            }
            catch (Exception ex) when (ex is SqlException or InvalidOperationException or TimeoutException)
            {
                // Sin evidencia de todo el folio se conserva el resultado incierto del COMMIT.
                return false;
            }
        }

        private static List<VentaParaCancelar> LeerFilasCancelacion(SqlCommand cmd)
        {
            using var r = cmd.ExecuteReader();
            var filas = new List<VentaParaCancelar>();
            while (r.Read())
            {
                filas.Add(new VentaParaCancelar(r.GetInt64(0), r.GetInt32(1), r.GetDecimal(2),
                    r.GetDecimal(3), r.GetDecimal(4), r.GetDateTime(5), r.GetDateTime(6), r.GetDateTime(7)));
            }
            return filas;
        }
    }
}
