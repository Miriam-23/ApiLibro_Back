using ApiLibro.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;

namespace ApiLibro.Data
{
    // Consultas de solo lectura para el reporte generado en el servidor
    public class ReporteDAO
    {
        string connectionString =
            ConfigurationManager.ConnectionStrings["LibreriaDBConnection"].ConnectionString;

        // Número de ventas e ingresos totales
        public Tuple<int, decimal> ResumenVentas()
        {
            using (var conn = new SqlConnection(connectionString))
            {
                var cmd = new SqlCommand("SELECT COUNT(*) AS N, ISNULL(SUM(Total), 0) AS T FROM Ventas", conn);
                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    r.Read();
                    return Tuple.Create(Convert.ToInt32(r["N"]), Convert.ToDecimal(r["T"]));
                }
            }
        }

        // Piezas vendidas (registros del historial con compra realizada)
        public int LibrosVendidos()
        {
            using (var conn = new SqlConnection(connectionString))
            {
                var cmd = new SqlCommand(
                    "SELECT ISNULL(SUM(Cantidad), 0) FROM HistorialCar WHERE CompraRealizada = 1", conn);
                conn.Open();
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        // Ventas agrupadas por mes desde una fecha
        public List<VentaMes> VentasPorMes(DateTime desde)
        {
            var lista = new List<VentaMes>();
            using (var conn = new SqlConnection(connectionString))
            {
                var cmd = new SqlCommand(@"
                    SELECT YEAR(Fecha) AS Anio, MONTH(Fecha) AS Mes,
                           COUNT(*) AS Ventas, ISNULL(SUM(Total), 0) AS Total
                    FROM Ventas
                    WHERE Fecha >= @desde
                    GROUP BY YEAR(Fecha), MONTH(Fecha)", conn);
                cmd.Parameters.AddWithValue("@desde", desde);
                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        lista.Add(new VentaMes
                        {
                            Anio = Convert.ToInt32(r["Anio"]),
                            Mes = Convert.ToInt32(r["Mes"]),
                            Ventas = Convert.ToInt32(r["Ventas"]),
                            Total = Convert.ToDecimal(r["Total"])
                        });
                    }
                }
            }
            return lista;
        }

        // Los libros con más piezas vendidas
        public List<LibroVendido> MasVendidos(int cantidad)
        {
            var lista = new List<LibroVendido>();
            using (var conn = new SqlConnection(connectionString))
            {
                var cmd = new SqlCommand(@"
                    SELECT TOP (@n) L.Titulo, L.Autor,
                           SUM(HC.Cantidad) AS Unidades,
                           SUM(HC.Cantidad * HC.Precio) AS Ingresos
                    FROM HistorialCar HC
                    INNER JOIN Libros L ON L.Id = HC.LibroId
                    WHERE HC.CompraRealizada = 1
                    GROUP BY L.Titulo, L.Autor
                    ORDER BY Unidades DESC, Ingresos DESC", conn);
                cmd.Parameters.AddWithValue("@n", cantidad);
                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        lista.Add(new LibroVendido
                        {
                            Titulo = r["Titulo"].ToString(),
                            Autor = r["Autor"].ToString(),
                            Unidades = Convert.ToInt32(r["Unidades"]),
                            Ingresos = Convert.ToDecimal(r["Ingresos"])
                        });
                    }
                }
            }
            return lista;
        }

        // Últimas ventas con el nombre del cliente
        public List<VentaReciente> UltimasVentas(int cantidad)
        {
            var lista = new List<VentaReciente>();
            using (var conn = new SqlConnection(connectionString))
            {
                var cmd = new SqlCommand(@"
                    SELECT TOP (@n) V.Id, V.CompraId, V.Fecha, V.Total, U.Usuario
                    FROM Ventas V
                    LEFT JOIN Usuarios U ON U.Id = V.UserId
                    ORDER BY V.Fecha DESC", conn);
                cmd.Parameters.AddWithValue("@n", cantidad);
                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        lista.Add(new VentaReciente
                        {
                            Id = Convert.ToInt32(r["Id"]),
                            CompraId = Convert.ToInt32(r["CompraId"]),
                            Fecha = Convert.ToDateTime(r["Fecha"]),
                            Total = Convert.ToDecimal(r["Total"]),
                            Usuario = r["Usuario"] == DBNull.Value ? "(sin usuario)" : r["Usuario"].ToString()
                        });
                    }
                }
            }
            return lista;
        }
    }
}
