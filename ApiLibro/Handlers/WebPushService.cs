using ApiLibro.Data;
using ApiLibro.Models;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Configuration;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace ApiLibro.Handlers
{
    // =====================================================================
    // Servicio de notificaciones PUSH (protocolo Web Push + VAPID)
    // ---------------------------------------------------------------------
    // 1) El mensaje se guarda en la tabla NotificacionesPush.
    // 2) Se envía un "aviso" SIN contenido al servicio push del navegador
    //    (FCM en Chrome/Edge, Mozilla en Firefox) firmado con VAPID (JWT ES256).
    // 3) El Service Worker despierta (evento "push"), consulta
    //    GET api/notificaciones/pendientes y muestra la notificación.
    // Al no llevar contenido no hace falta cifrar el mensaje (RFC 8291),
    // así que no se necesita ninguna librería extra.
    // =====================================================================
    public static class WebPushService
    {
        private static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        private static string ClavePublica => ConfigurationManager.AppSettings["VapidPublicKey"];
        private static string ClavePrivada => ConfigurationManager.AppSettings["VapidPrivateKey"];
        private static string Contacto => ConfigurationManager.AppSettings["VapidSubject"] ?? "mailto:admin@libreriafantasy.com";

        public static string ObtenerClavePublica() => ClavePublica;

        static WebPushService()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        // Notifica a un usuario (todos sus navegadores suscritos)
        public static void NotificarUsuario(int usuarioId, string titulo, string cuerpo, string url = null)
        {
            EnSegundoPlano(() => Enviar(new NotificacionesDAO().Suscripciones(usuarioId), titulo, cuerpo, url));
        }

        // Notifica a todos los suscriptores (p. ej. nuevo libro en el catálogo)
        public static void NotificarTodos(string titulo, string cuerpo, string url = null)
        {
            EnSegundoPlano(() => Enviar(new NotificacionesDAO().Suscripciones(null), titulo, cuerpo, url));
        }

        // Envía y devuelve cuántos avisos aceptó el servicio push
        public static async Task<int> Enviar(System.Collections.Generic.List<PushSuscripcion> destinos,
                                             string titulo, string cuerpo, string url)
        {
            var dao = new NotificacionesDAO();
            int enviados = 0;

            foreach (var s in destinos)
            {
                try
                {
                    dao.AgregarMensaje(s.Id, titulo, cuerpo, url);
                    var codigo = await EnviarAviso(s.Endpoint);

                    if (codigo == HttpStatusCode.Created || codigo == HttpStatusCode.OK)
                        enviados++;
                    else if (codigo == HttpStatusCode.NotFound || codigo == HttpStatusCode.Gone)
                        dao.EliminarSuscripcion(s.Endpoint); // el usuario revocó el permiso
                    else
                        System.Diagnostics.Trace.TraceWarning($"Web Push respondió {(int)codigo} para {s.Endpoint}");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError("Error al enviar push: " + ex.Message);
                }
            }
            return enviados;
        }

        // POST al endpoint del navegador, sin cuerpo, con encabezados VAPID
        private static async Task<HttpStatusCode> EnviarAviso(string endpoint)
        {
            var uri = new Uri(endpoint);
            var audiencia = uri.Scheme + "://" + uri.Host;

            var peticion = new HttpRequestMessage(HttpMethod.Post, uri);
            peticion.Headers.TryAddWithoutValidation("TTL", "86400");        // se conserva hasta 24 h
            peticion.Headers.TryAddWithoutValidation("Urgency", "normal");
            peticion.Headers.TryAddWithoutValidation("Authorization",
                $"vapid t={CrearJwtVapid(audiencia)}, k={ClavePublica}");
            peticion.Content = new ByteArrayContent(new byte[0]);

            using (var respuesta = await http.SendAsync(peticion))
                return respuesta.StatusCode;
        }

        // JWT firmado con ES256 usando la llave privada VAPID (Web.config)
        private static string CrearJwtVapid(string audiencia)
        {
            byte[] publica = Base64UrlEncoder.DecodeBytes(ClavePublica);   // 65 bytes: 0x04 | X | Y
            byte[] privada = Base64UrlEncoder.DecodeBytes(ClavePrivada);   // 32 bytes

            var x = new byte[32]; var y = new byte[32];
            Buffer.BlockCopy(publica, 1, x, 0, 32);
            Buffer.BlockCopy(publica, 33, y, 0, 32);

            var ecdsa = ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                D = privada,
                Q = new ECPoint { X = x, Y = y }
            });

            var credenciales = new SigningCredentials(new ECDsaSecurityKey(ecdsa), SecurityAlgorithms.EcdsaSha256);
            var token = new JwtSecurityToken(
                audience: audiencia,
                claims: new[] { new Claim("sub", Contacto) },
                expires: DateTime.UtcNow.AddHours(12),
                signingCredentials: credenciales);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        // No bloquea la respuesta de la API mientras se envían los avisos
        private static void EnSegundoPlano(Func<Task> trabajo)
        {
            HostingEnvironment.QueueBackgroundWorkItem(async cancelacion =>
            {
                try { await trabajo(); }
                catch (Exception ex) { System.Diagnostics.Trace.TraceError("Push: " + ex.Message); }
            });
        }
    }
}
