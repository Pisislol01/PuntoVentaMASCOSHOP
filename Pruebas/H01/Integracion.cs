using System;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using MASCOSHOP.Business;
using MASCOSHOP.DTO;
using Microsoft.Data.SqlClient;
using static MASCOSHOP.Pruebas.H01.Program;

namespace MASCOSHOP.Pruebas.H01;

internal static partial class Integracion
{
    private const string MotivoPrueba = "Corrección de captura d'Ángel";

    private sealed class ConexionSinAcuse(string cadena, bool aplicar) : ConexionDB(cadena)
    {
        public int Intentos { get; private set; }

        protected override void ConfirmarTransaccion(SqlTransaction tx)
        {
            Intentos++;
            if (aplicar) base.ConfirmarTransaccion(tx);
            throw new TimeoutException("Simulación de pérdida del acuse del servidor.");
        }
    }

    internal static void Ejecutar(string instancia, bool temporal = false)
    {
        var cadena = new SqlConnectionStringBuilder
        {
            DataSource = instancia, InitialCatalog = "MASCOSHOP_Pruebas", IntegratedSecurity = true,
            ConnectTimeout = 5, TrustServerCertificate = instancia.StartsWith(@"(localdb)\", StringComparison.OrdinalIgnoreCase)
        }.ConnectionString;
        using var db = new SqlConnection(cadena);
        db.Open();
        using var verificarBase = new SqlCommand("SELECT DB_NAME()", db);
        if ((string)verificarBase.ExecuteScalar() != "MASCOSHOP_Pruebas")
            throw new InvalidOperationException("Base de pruebas incorrecta.");
        using var esquema = new SqlCommand("""
            IF OBJECT_ID(N'dbo.VentasCanceladas', N'U') IS NULL
                OR OBJECT_ID(N'dbo.VentasNetas', N'V') IS NULL
                OR OBJECT_ID(N'dbo.ReversionesVenta', N'U') IS NULL
                OR OBJECT_ID(N'dbo.ImportacionVentasCSV', N'U') IS NULL
                OR COL_LENGTH(N'dbo.Ventas', N'VentaId') IS NULL
                OR TYPE_ID(N'dbo.IdsVentaCancelacion') IS NULL
                THROW 51004, N'Aplique las migraciones de CSV, H01 y H02 antes de probar.', 1;
            """, db);
        esquema.ExecuteNonQuery();

        if (temporal)
        {
            const string prefijo = @"(localdb)\H01_";
            if (!instancia.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase) ||
                !Guid.TryParseExact(instancia.Substring(prefijo.Length), "N", out _))
                throw new InvalidOperationException("Las pruebas de esquema requieren la instancia desechable.");
            ProbarAltas(db, cadena);
            ProbarLote(db, cadena);
            MedirCorte(db);
        }

        int id = Random.Shared.Next(100000000, 200000000);
        byte[] huella = RandomNumberGenerator.GetBytes(32);
        string etiqueta = "H01-" + Guid.NewGuid();
        void EjecutarSql(string sql)
        {
            using var cmd = new SqlCommand(sql, db);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            cmd.Parameters.Add("@bulto", SqlDbType.Int).Value = id + 1;
            cmd.Parameters.Add("@huella", SqlDbType.Binary, 32).Value = huella;
            cmd.Parameters.Add("@nombre", SqlDbType.VarChar, 255).Value = etiqueta;
            cmd.ExecuteNonQuery();
        }

        // Solo filas sintéticas. Si hay una colisión, el alta completa se revierte antes del try.
        EjecutarSql("""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            INSERT dbo.Productos (ID, Categoria, Subcategoria, Producto)
                VALUES (@id, 'H01', 'kg', @nombre), (@bulto, 'H01', 'bulto', @nombre);
            INSERT dbo.Inventario (ID, Compra_ini, Compra, Venta, Existencia, TimeStampUltimaModificacion)
                VALUES (@id, 0, 10, 0, 10, GETDATE()), (@bulto, 0, 1, 0, 1, GETDATE());
            INSERT dbo.Precios (ID, Precio_compra, Precio_venta, TimeStampUltimaModificacion)
                VALUES (@id, 65, 90, GETDATE());
            INSERT dbo.RelacionCroquetaBulto (IDCroqueta, IDBulto, KilosBultos, TimeStampUltimaModificacion)
                VALUES (@id, @bulto, 15, GETDATE());
            COMMIT TRANSACTION;
            """);
        try
        {
            var conexion = new ConexionDB(cadena);
            var gestor = new GestorVentas(conexion);
            var hoy = DateTime.Today;
            Inventario Saldo(int producto) => conexion.EnTransaccionInventario(tx => conexion.LeerInventarioVenta(tx, producto));
            int Filas(DateTime fecha) => gestor.ObtenerVentasPorFecha2(fecha).Count(v => v.ID == id);

            gestor.ProcesarVenta(id, 1, hoy.AddDays(-1), huella, 1);
            gestor.ProcesarVenta(id, 1, hoy);
            gestor.ProcesarVentaPorPrecio(id, 90.10m, hoy);
            gestor.ProcesarVenta(id, 1, hoy, huella, 2);
            var previo = gestor.PrepararCancelacion(id, 1);
            Comprobar(previo.Ventas.Count == 3 && previo.Importe == 270.10m && previo.Ganancia == 75.10m &&
                Filas(hoy) == 3 && Saldo(id).Existencia == 6 && !conexion.CancelacionConfirmada(previo),
                "T05 la vista previa sin confirmar no toca ventas, reversiones ni inventario");

            new GestorVentas(new ConexionDB(cadena)).ProcesarVenta(id, 1, hoy);
            Rechazar(() => gestor.ConfirmarCancelacion(previo, MotivoPrueba), "cambiaron", "T06 venta intercalada desde otra caja");
            Comprobar(Filas(hoy) == 4 && Saldo(id).Existencia == 5 && !conexion.CancelacionConfirmada(previo),
                "T06 se conservan las cuatro ventas");

            var actual = gestor.PrepararCancelacion(id, 1);
            EjecutarSql("UPDATE dbo.Inventario SET Existencia = 99999999.99 WHERE ID = @id;");
            Rechazar(() => gestor.ConfirmarCancelacion(actual, MotivoPrueba), "excede", "T06 falla de reposición después de registrar reversiones");
            Comprobar(Filas(hoy) == 4 && Saldo(id).Existencia == 99999999.99m && !conexion.CancelacionConfirmada(actual),
                "T06 rollback de reversiones e inventario");
            EjecutarSql("""
                UPDATE dbo.Inventario SET Existencia = 5 WHERE ID = @id;
                UPDATE dbo.Precios SET Precio_venta = 100 WHERE ID = @id;
                """);
            var otra = gestor.PrepararCancelacion(id, 1);
            var dia = gestor.ObtenerVentasPorFecha(hoy);
            var total = gestor.ObtenerTotalVentas();
            bool Cancelar(CancelacionVenta s)
            {
                try { new GestorVentas(new ConexionDB(cadena)).ConfirmarCancelacion(s, MotivoPrueba); return true; }
                catch (InvalidOperationException ex) when (ex.Message.Contains("cambiaron")) { return false; }
            }
            var t1 = Task.Run(() => Cancelar(actual));
            var t2 = Task.Run(() => Cancelar(otra));
            Task.WaitAll(t1, t2);
            Comprobar(t1.Result != t2.Result, "T06 solo una de las dos cajas confirma");
            var aplicada = t1.Result ? actual : otra;
            Comprobar(conexion.CancelacionConfirmada(aplicada) && !conexion.CancelacionConfirmada(t1.Result ? otra : actual),
                "T06 conciliación por folio y detalle exacto");
            VerificarReversiones(db, aplicada);
            Comprobar(!Cancelar(aplicada) && Saldo(id).Existencia == 9 && Saldo(id).Venta == 1,
                "T06 el reintento no duplica la reposición");
            var neto = gestor.ObtenerVentasPorFecha(hoy);
            var ajustes = new Ajustes();
            decimal Caja(Ventas v) => gestor.ObtenerEfectivoReal(v, new Compras(), ajustes);
            Comprobar(dia.Precio - neto.Precio == 360.10m &&
                gestor.ObtenerGananciaTotal(dia, ajustes) - gestor.ObtenerGananciaTotal(neto, ajustes) == 100.10m &&
                Caja(total) - Caja(gestor.ObtenerTotalVentas()) == 360.10m,
                "T05 corte, ganancia y caja con precios originales");
            Rechazar(() => gestor.ProcesarVenta(id, 1, hoy, huella, 2), "ya fue importada", "T07/T09 marca CSV conservada");
            Comprobar(Filas(hoy) == 0 && Filas(hoy.AddDays(-1)) == 1, "T07 se respeta la venta histórica");
            gestor.ProcesarVenta(id, 11, hoy);
            gestor.ConfirmarCancelacion(gestor.PrepararCancelacion(id, 11), MotivoPrueba);
            Comprobar(Saldo(id).Existencia == 24 && Saldo(id).Compra == 25 && Saldo(id + 1).Existencia == 0,
                "T07 se reponen kilos y el bulto sigue abierto");

            // Simula una vista previa del día anterior que quedó abierta hasta después de medianoche.
            var anterior = new CancelacionVenta(conexion.ConsultarCancelacion(id, 1, hoy.AddDays(-1)));
            gestor.ProcesarVenta(id, 1, hoy);
            Comprobar(!Cancelar(aplicada) && Filas(hoy) == 1, "T06 una solicitud vieja no afecta ventas nuevas");
            gestor.ConfirmarCancelacion(anterior, MotivoPrueba);
            Comprobar(Filas(hoy) == 1 && Filas(hoy.AddDays(-1)) == 0 && Saldo(id).Existencia == 24,
                "T07 se conserva la fecha de la vista previa al cambiar de día");

            var pendiente = gestor.PrepararCancelacion(id, 1);
            var antes = new ConexionSinAcuse(cadena, aplicar: false);
            bool aviso = false;
            try { new GestorVentas(antes).ConfirmarCancelacion(pendiente, MotivoPrueba); }
            catch (CancelacionInciertaException ex) { aviso = ex.Message.Contains(pendiente.Folio.ToString()); }
            Comprobar(aviso && antes.Intentos == 1 && !conexion.CancelacionConfirmada(pendiente) &&
                Filas(hoy) == 1 && Saldo(id).Existencia == 24,
                "T06 fallo antes del commit: aviso con folio, sin cambios ni reintentos");

            var despues = new ConexionSinAcuse(cadena, aplicar: true);
            var verificada = gestor.PrepararCancelacion(id, 1);
            new GestorVentas(despues).ConfirmarCancelacion(verificada, MotivoPrueba);
            Comprobar(despues.Intentos == 1 && conexion.CancelacionConfirmada(verificada) &&
                Filas(hoy) == 0 && Saldo(id).Existencia == 25 && Saldo(id).Venta == 0,
                "T06 falta el acuse después del commit: confirma por folio y repone una sola vez");

            ProbarInventario(cadena, id, huella, EjecutarSql);
        }
        finally
        {
            EjecutarSql("""
                BEGIN TRANSACTION;
                IF (SELECT COUNT(*) FROM dbo.Productos WHERE ID IN (@id, @bulto) AND Producto = @nombre) <> 2
                    THROW 51003, N'No se reconocieron los productos de prueba.', 1;
                DELETE dbo.ImportacionVentasCSV WHERE HuellaArchivo = @huella;
                DELETE r FROM dbo.ReversionesVenta r JOIN dbo.Ventas v ON v.VentaId = r.VentaId WHERE v.ID = @id;
                DELETE dbo.Ventas WHERE ID = @id;
                DELETE dbo.RelacionCroquetaBulto WHERE IDCroqueta = @id AND IDBulto = @bulto;
                DELETE dbo.Precios WHERE ID = @id;
                DELETE dbo.Inventario WHERE ID IN (@id, @bulto);
                DELETE dbo.Productos WHERE ID IN (@id, @bulto);
                COMMIT TRANSACTION;
                """);
        }
    }
}
