using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using MASCOSHOP.Business;
using MASCOSHOP.DTO;
using Microsoft.Data.SqlClient;
using static MASCOSHOP.Pruebas.H01.Program;

namespace MASCOSHOP.Pruebas.H01;

internal static partial class Integracion
{
    private static void VerificarReversiones(SqlConnection db, CancelacionVenta grupo)
    {
        using var cmd = new SqlCommand("""
            SELECT r.VentaId, r.Motivo, r.Operador, r.UsuarioSql, r.FechaCancelacion,
                   v.ID, v.Cantidad, v.Precio, v.Ganancia, v.Fecha, v.TimeStampAlta, v.TimeStampUltimaModificacion
            FROM dbo.ReversionesVenta r
            JOIN dbo.Ventas v ON r.VentaId = v.VentaId
            WHERE r.Folio = @Folio ORDER BY r.VentaId;
            """, db);
        cmd.Parameters.Add("@Folio", SqlDbType.UniqueIdentifier).Value = grupo.Folio;
        using var r = cmd.ExecuteReader();
        using var cuenta = WindowsIdentity.GetCurrent();
        DateTime? fecha = null;
        foreach (var venta in grupo.Ventas)
        {
            if (!r.Read()) throw new Exception("Falta una venta original del grupo.");
            fecha ??= r.GetDateTime(4);
            if (r.GetString(1) != MotivoPrueba || r.GetString(2) != cuenta.Name ||
                string.IsNullOrWhiteSpace(r.GetString(3)) || r.GetDateTime(4) != fecha ||
                venta != new VentaParaCancelar(r.GetInt64(0), r.GetInt32(5), r.GetDecimal(6),
                    r.GetDecimal(7), r.GetDecimal(8), r.GetDateTime(9), r.GetDateTime(10), r.GetDateTime(11)))
                throw new Exception("Datos de reversión u original incorrectos.");
        }
        Comprobar(!r.Read(), "T05 originales intactos, motivo, operador, cuenta SQL, fecha y folio del grupo");
    }

    private static void ProbarLote(SqlConnection db, string cadena)
    {
        var conexion = new ConexionDB(cadena);
        var ventas = new GestorVentas(conexion);
        int id = new GestorProductos(conexion).DarDeAlta("T09", "Grupo", "CSV", 1, 65, 90);
        var hoy = DateTime.Today;
        string Fila(int cantidad) => $"{id},{cantidad},{hoy:yyyy-MM-dd}\r\n";
        const string encabezado = "ID,Cantidad,Fecha\r\n";
        string lote = encabezado + Fila(1) + Fila(2);
        GestorLotes.Resultado Importar(string contenido)
        {
            var resultado = GestorLotes.ProcesarContenido(Encoding.UTF8.GetBytes(contenido),
                Path.GetTempPath(), conexion, () => true);
            File.Delete(resultado.RutaLog);
            return resultado;
        }
        void Reponer(int unidades) => new GestorInventario(conexion).AgregarProductoInventario(id, unidades);
        int Activas() => ventas.ObtenerVentasPorFecha2(hoy).Count(v => v.ID == id);

        Comprobar(Importar(lote) is { Correctas: 1, Rechazadas: 1, Omitidas: 0 } && Activas() == 1,
            "T09 la fila sin existencias queda pendiente");
        Reponer(2);
        Comprobar(Importar(lote) is { Correctas: 1, Rechazadas: 0, Omitidas: 1 } && Activas() == 2,
            "T09 archivo idéntico procesa solo la pendiente");
        Comprobar(Importar(encabezado + Fila(3)) is { Rechazadas: 1 }, "T09 segundo lote sin stock");
        Reponer(5);
        Comprobar(Importar(encabezado + Fila(3).Replace(",3,", ",3.00,")) is { Correctas: 1 } && Activas() == 3,
            "T09 lote corregido con la pendiente exclusivamente");

        ventas.ProcesarVenta(id, 1, hoy);
        ventas.ProcesarVentaPorPrecio(id, 90.10m, hoy);
        var grupo = ventas.PrepararCancelacion(id, 1);
        Comprobar(grupo.Ventas.Count == 3 && grupo.Importe == 270.10m && Activas() == 5,
            "T05 tres coincidencias exactas de cinco ventas activas");
        var antes = ventas.ObtenerVentasPorFecha(hoy);
        ventas.ConfirmarCancelacion(grupo, MotivoPrueba);
        VerificarReversiones(db, grupo);
        var despues = ventas.ObtenerVentasPorFecha(hoy);
        Comprobar(Activas() == 2 && antes.Precio - despues.Precio == 270.10m &&
            antes.Ganancia - despues.Ganancia == 75.10m,
            "T05 se revierten solo las tres coincidencias por sus importes y márgenes originales");
        Comprobar(Importar(lote) is { Omitidas: 2, Correctas: 0, Rechazadas: 0 } && Activas() == 2,
            "T09 reimportar no reactiva la venta cancelada ni duplica la vigente");
        Rechazar(() => ventas.PrepararCancelacion(id, 1), "No hay ventas", "T05 sin doble reversión");

        using var duplicar = new SqlCommand("""
            INSERT dbo.ReversionesVenta (VentaId, Folio, Motivo, Operador)
            VALUES (@id, NEWID(), 'Duplicado', 'Prueba');
            """, db);
        duplicar.Parameters.Add("@id", SqlDbType.BigInt).Value = grupo.Ventas[0].VentaId;
        bool unica = false;
        try { duplicar.ExecuteNonQuery(); }
        catch (SqlException ex) when (ex.Number is 2627 or 2601) { unica = true; }
        Comprobar(unica, "T05 SQL Server impide una segunda reversión de la misma venta");
    }
}
