using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using MASCOSHOP.DTO;

namespace MASCOSHOP
{
    partial class ConexionDB
    {
        // Permite probar la pérdida del acuse a ambos lados del commit con una transacción real.
        protected virtual void ConfirmarTransaccion(SqlTransaction tx) => tx.Commit();

        internal T EnTransaccionInventario<T>(Func<SqlTransaction, T> operacion, Guid? folioCancelacion = null)
        {
            // Usa la misma configuración que el resto de la aplicación.
            using var db = new SqlConnection(cn.ConnectionString);
            db.Open();
            using var tx = db.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                T resultado = operacion(tx);
                try
                {
                    ConfirmarTransaccion(tx);
                }
                catch (Exception ex) when (folioCancelacion.HasValue)
                {
                    throw new CancelacionInciertaException(folioCancelacion.Value, ex);
                }
                return resultado;
            }
            catch
            {
                try { tx.Rollback(); }
                catch (Exception) { /* Conserva el error original. */ }
                throw;
            }
        }

        private static SqlCommand ComandoVenta(SqlTransaction tx, string sql) =>
            new SqlCommand(sql, tx.Connection, tx);

        private static void DecimalVenta(SqlCommand cmd, string nombre, decimal valor)
        {
            if (Math.Abs(valor) > 99999999.99m || valor != Math.Round(valor, 2))
                throw new InvalidOperationException($"{nombre} fuera del rango de DECIMAL(10,2).");
            var p = cmd.Parameters.Add(nombre, SqlDbType.Decimal);
            p.Precision = 10;
            p.Scale = 2;
            p.Value = valor;
        }

        internal Precios LeerPreciosVenta(SqlTransaction tx, int id)
        {
            using var cmd = ComandoVenta(tx, @"SELECT pr.Precio_compra, pr.Precio_venta
                FROM Productos p INNER JOIN Precios pr ON p.ID = pr.ID WHERE p.ID = @ID");
            cmd.Parameters.Add("@ID", SqlDbType.Int).Value = id;
            using var r = cmd.ExecuteReader();
            if (!r.Read()) throw new InvalidOperationException($"No existe producto o precio para ID={id}.");
            return new Precios { ID = id, PrecioCompra = r.GetDecimal(0), PrecioVenta = r.GetDecimal(1) };
        }

        internal Inventario LeerInventarioVenta(SqlTransaction tx, int id)
        {
            using var cmd = ComandoVenta(tx, @"SELECT Compra_ini, Compra, Venta, Existencia
                FROM dbo.Inventario WITH (UPDLOCK, HOLDLOCK) WHERE ID = @ID");
            cmd.Parameters.Add("@ID", SqlDbType.Int).Value = id;
            using var r = cmd.ExecuteReader();
            if (!r.Read()) throw new InvalidOperationException($"No existe inventario para ID={id}.");
            return new Inventario { ID = id, CompraIni = r.GetDecimal(0), Compra = r.GetDecimal(1),
                Venta = r.GetDecimal(2), Existencia = r.GetDecimal(3) };
        }

        internal List<RelacionCroquetaBulto> LeerRelacionesVenta(SqlTransaction tx, int id)
        {
            using var cmd = ComandoVenta(tx, @"SELECT IDBulto, KilosBultos FROM RelacionCroquetaBulto
                WHERE IDCroqueta = @ID ORDER BY KilosBultos DESC, IDBulto ASC");
            cmd.Parameters.Add("@ID", SqlDbType.Int).Value = id;
            using var r = cmd.ExecuteReader();
            var lista = new List<RelacionCroquetaBulto>();
            while (r.Read()) lista.Add(new RelacionCroquetaBulto { IDCroqueta = id,
                IDBulto = r.GetInt32(0), KilosBultos = r.GetDecimal(1) });
            return lista;
        }

        // Solo para saldos leídos con LeerInventarioVenta dentro de la misma transacción.
        internal void GuardarInventarioVenta(SqlTransaction tx, Inventario inv)
        {
            if (inv.Existencia < 0) throw new InvalidOperationException("La existencia no puede ser negativa.");
            using var cmd = ComandoVenta(tx, @"UPDATE dbo.Inventario SET Compra = @Compra,
                Venta = @Venta, Existencia = @Existencia, TimeStampUltimaModificacion = @Modificado
                WHERE ID = @ID;
                SELECT @@ROWCOUNT;");
            DecimalVenta(cmd, "@Compra", inv.Compra);
            DecimalVenta(cmd, "@Venta", inv.Venta);
            DecimalVenta(cmd, "@Existencia", inv.Existencia);
            EjecutarCambioInventario(cmd, inv.ID);
        }

        internal int SumarEntradaInventario(SqlTransaction tx, int id, decimal cantidad)
        {
            // SQL Server suma sobre la fila actual, incluso si tuvo que esperar a otra caja.
            // Compra puede ser negativa por una conversión de bultos.
            using var cmd = ComandoVenta(tx, """
                UPDATE i
                   SET Compra = nuevo.Compra,
                       Existencia = nuevo.Existencia,
                       TimeStampUltimaModificacion = @Modificado
                  FROM dbo.Inventario AS i
                 CROSS APPLY (VALUES (
                    TRY_CONVERT(decimal(10,2), i.Compra + @Cantidad),
                    TRY_CONVERT(decimal(10,2), i.Existencia + @Cantidad)
                 )) AS nuevo(Compra, Existencia)
                 WHERE i.ID = @ID AND @Cantidad > 0
                   AND nuevo.Existencia >= 0 AND nuevo.Existencia > i.Existencia
                   AND nuevo.Compra - i.Compra = nuevo.Existencia - i.Existencia;
                SELECT @@ROWCOUNT;
                """);
            // Conservar la escala capturada hasta la suma, como en la entrada manual anterior.
            var p = cmd.Parameters.Add("@Cantidad", SqlDbType.Decimal);
            p.Scale = Math.Max((byte)2, cantidad.Scale);
            p.Precision = (byte)(8 + p.Scale);
            p.Value = cantidad;
            return EjecutarCambioInventario(cmd, id);
        }

        private static int EjecutarCambioInventario(SqlCommand cmd, int id)
        {
            cmd.Parameters.Add("@ID", SqlDbType.Int).Value = id;
            cmd.Parameters.Add("@Modificado", SqlDbType.DateTime).Value = DateTime.Now;
            if (cmd.ExecuteScalar() is not int filas || filas != 1)
                throw new InvalidOperationException(
                    $"No se actualizó el inventario del producto {id}. Verifique el ID, los decimales y los límites de los saldos.");
            return filas;
        }

        internal void InsertarVentaTransaccional(SqlTransaction tx, Ventas venta)
        {
            using var cmd = ComandoVenta(tx, @"INSERT INTO Ventas
                (ID, Cantidad, Precio, Ganancia, Fecha, TimeStampUltimaModificacion)
                VALUES (@ID, @Cantidad, @Precio, @Ganancia, @Fecha, @Modificado)");
            cmd.Parameters.Add("@ID", SqlDbType.Int).Value = venta.ID;
            DecimalVenta(cmd, "@Cantidad", venta.Cantidad);
            DecimalVenta(cmd, "@Precio", venta.Precio);
            DecimalVenta(cmd, "@Ganancia", venta.Ganancia);
            cmd.Parameters.Add("@Fecha", SqlDbType.Date).Value = venta.Fecha.Date;
            cmd.Parameters.Add("@Modificado", SqlDbType.DateTime).Value = DateTime.Now;
            if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("No se insertó la venta.");
        }

        internal void VerificarSoporteImportacion()
        {
            using var db = new SqlConnection(cn.ConnectionString);
            db.Open();
            using var cmd = new SqlCommand("SELECT OBJECT_ID(N'dbo.ImportacionVentasCSV', N'U')", db);
            var valor = cmd.ExecuteScalar();
            if (valor == null || valor == DBNull.Value)
                throw new InvalidOperationException("Ejecute primero Respaldo/Migracion_ImportacionVentasCSV.sql en la base configurada.");
        }

        internal void ReservarLineaImportacion(SqlTransaction tx, byte[] huella, long linea)
        {
            using var cmd = ComandoVenta(tx, @"IF EXISTS (SELECT 1 FROM dbo.ImportacionVentasCSV WITH (UPDLOCK, HOLDLOCK)
                WHERE HuellaArchivo = @Huella AND Linea = @Linea)
                SELECT CAST(0 AS int);
                ELSE BEGIN
                    INSERT INTO dbo.ImportacionVentasCSV (HuellaArchivo, Linea) VALUES (@Huella, @Linea);
                    SELECT CAST(1 AS int);
                END");
            cmd.Parameters.Add("@Huella", SqlDbType.Binary, 32).Value = huella;
            cmd.Parameters.Add("@Linea", SqlDbType.BigInt).Value = linea;
            if ((int)cmd.ExecuteScalar() == 0)
                throw new VentaYaImportadaException();
        }
    }

    internal sealed class VentaYaImportadaException : InvalidOperationException
    {
        public VentaYaImportadaException() : base("La línea de este archivo ya fue importada.") { }
    }
}
