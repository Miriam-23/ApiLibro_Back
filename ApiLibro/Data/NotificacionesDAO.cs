using ApiLibro.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;

namespace ApiLibro.Data
{
    // Acceso a las tablas PushSuscripciones y NotificacionesPush
    // (se crean con el script ScriptNotificaciones.sql)
    public class NotificacionesDAO
    {
        string connectionString =
            ConfigurationManager.ConnectionStrings["LibreriaDBConnection"].ConnectionString;

        // Guarda (o reemplaza) la suscripción de un navegador
        public void GuardarSuscripcion(PushSuscripcion s)
        {
            using (var conn = new SqlConnection(connectionString))
            {
                conn.Open();
                // Un mismo navegador (endpoint) solo puede pertenecer a un usuario
                var borrar = new SqlCommand("DELETE FROM PushSuscripciones WHERE Endpoint=@endpoint", conn);
                borrar.Parameters.AddWithValue("@endpoint", s.Endpoint);
                borrar.ExecuteNonQuery();

                var insertar = new SqlCommand(@"
                    INSERT INTO PushSuscripciones (UserId, Endpoint, P256dh, Auth, Fecha)
                    VALUES (@userId, @endpoint, @p256dh, @auth, GETDATE())", conn);
                insertar.Parameters.AddWithValue("@userId", s.UserId);
                insertar.Parameters.AddWithValue("@endpoint", s.Endpoint);
                insertar.Parameters.AddWithValue("@p256dh", (object)s.P256dh ?? DBNull.Value);
                insertar.Parameters.AddWithValue("@auth", (object)s.Auth ?? DBNull.Value);
                insertar.ExecuteNonQuery();
            }
        }

        public void EliminarSuscripcion(string endpoint)
        {
            using (var conn = new SqlConnection(connectionString))
            {
                var cmd = new SqlCommand("DELETE FROM PushSuscripciones WHERE Endpoint=@endpoint", conn);
                cmd.Parameters.AddWithValue("@endpoint", endpoint);
                conn.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // usuarioId = null -> todas las suscripciones
        public List<PushSuscripcion> Suscripciones(int? usuarioId)
        {
            var lista = new List<PushSuscripcion>();
            using (var conn = new SqlConnection(connectionString))
            {
                var cmd = new SqlCommand(usuarioId.HasValue
                    ? "SELECT * FROM PushSuscripciones WHERE UserId=@userId"
                    : "SELECT * FROM PushSuscripciones", conn);
                if (usuarioId.HasValue) cmd.Parameters.AddWithValue("@userId", usuarioId.Value);
                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        lista.Add(new PushSuscripcion
                        {
                            Id = Convert.ToInt32(r["Id"]),
                            UserId = Convert.ToInt32(r["UserId"]),
                            Endpoint = r["Endpoint"].ToString(),
                            P256dh = r["P256dh"]?.ToString(),
                            Auth = r["Auth"]?.ToString(),
                            Fecha = Convert.ToDateTime(r["Fecha"])
                        });
                    }
                }
            }
            return lista;
        }

        // Deja el mensaje en espera para que el Service Worker lo recoja
        public void AgregarMensaje(int suscripcionId, string titulo, string cuerpo, string url)
        {
            using (var conn = new SqlConnection(connectionString))
            {
                var cmd = new SqlCommand(@"
                    INSERT INTO NotificacionesPush (SuscripcionId, Titulo, Cuerpo, Url, Fecha, Entregada)
                    VALUES (@id, @titulo, @cuerpo, @url, GETDATE(), 0)", conn);
                cmd.Parameters.AddWithValue("@id", suscripcionId);
                cmd.Parameters.AddWithValue("@titulo", titulo ?? "");
                cmd.Parameters.AddWithValue("@cuerpo", cuerpo ?? "");
                cmd.Parameters.AddWithValue("@url", (object)url ?? DBNull.Value);
                conn.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // Devuelve los mensajes no entregados de un navegador y los marca como entregados
        public List<NotificacionPush> TomarPendientes(string endpoint)
        {
            var lista = new List<NotificacionPush>();
            using (var conn = new SqlConnection(connectionString))
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    var cmd = new SqlCommand(@"
                        SELECT TOP 5 N.Id, N.Titulo, N.Cuerpo, N.Url, N.Fecha
                        FROM NotificacionesPush N
                        INNER JOIN PushSuscripciones S ON S.Id = N.SuscripcionId
                        WHERE S.Endpoint = @endpoint AND N.Entregada = 0
                        ORDER BY N.Fecha", conn, tx);
                    cmd.Parameters.AddWithValue("@endpoint", endpoint);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            lista.Add(new NotificacionPush
                            {
                                Id = Convert.ToInt32(r["Id"]),
                                Titulo = r["Titulo"].ToString(),
                                Cuerpo = r["Cuerpo"].ToString(),
                                Url = r["Url"] == DBNull.Value ? null : r["Url"].ToString(),
                                Fecha = Convert.ToDateTime(r["Fecha"])
                            });
                        }
                    }

                    foreach (var n in lista)
                    {
                        var marcar = new SqlCommand("UPDATE NotificacionesPush SET Entregada = 1 WHERE Id = @id", conn, tx);
                        marcar.Parameters.AddWithValue("@id", n.Id);
                        marcar.ExecuteNonQuery();
                    }
                    tx.Commit();
                }
            }
            return lista;
        }
    }
}
