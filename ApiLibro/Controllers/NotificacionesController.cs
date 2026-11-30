using ApiLibro.Data;
using ApiLibro.Handlers;
using ApiLibro.Models;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Http;

namespace ApiLibro.Controllers
{
    // Servicio de notificaciones push de la librería
    [RoutePrefix("api/notificaciones")]
    public class NotificacionesController : ApiController
    {
        NotificacionesDAO dao = new NotificacionesDAO();

        private Usuarios UsuarioActual()
        {
            var token = Request.Headers.Authorization?.Parameter;
            return string.IsNullOrEmpty(token) ? null : new UsuariosDAO().GetByToken(token);
        }

        // Llave pública VAPID que el navegador necesita para suscribirse
        // GET api/notificaciones/clave-publica
        [HttpGet, Route("clave-publica")]
        public IHttpActionResult ClavePublica()
        {
            return Ok(new { clave = WebPushService.ObtenerClavePublica() });
        }

        // El navegador registra su suscripción
        // POST api/notificaciones/suscripcion
        [HttpPost, Route("suscripcion"), CustomAuthorize]
        public IHttpActionResult Suscribir(SuscripcionDTO datos)
        {
            if (datos == null || string.IsNullOrWhiteSpace(datos.Endpoint) || !datos.Endpoint.StartsWith("https://"))
                return Content(HttpStatusCode.BadRequest, new { mensaje = "Suscripción inválida" });

            var usuario = UsuarioActual();
            dao.GuardarSuscripcion(new PushSuscripcion
            {
                UserId = usuario.Id,
                Endpoint = datos.Endpoint,
                P256dh = datos.Keys?.P256dh,
                Auth = datos.Keys?.Auth
            });
            return Ok(new { mensaje = "Notificaciones push activadas" });
        }

        // El usuario desactiva las notificaciones en este navegador
        // POST api/notificaciones/cancelar
        [HttpPost, Route("cancelar"), CustomAuthorize]
        public IHttpActionResult Cancelar(SuscripcionDTO datos)
        {
            if (!string.IsNullOrWhiteSpace(datos?.Endpoint)) dao.EliminarSuscripcion(datos.Endpoint);
            return Ok(new { mensaje = "Notificaciones push desactivadas" });
        }

        // Lo consulta el Service Worker al recibir un push (no tiene el token de sesión;
        // el endpoint, que solo conoce ese navegador, sirve como identificador)
        // GET api/notificaciones/pendientes?endpoint=...
        [HttpGet, Route("pendientes")]
        public IHttpActionResult Pendientes(string endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint)) return Ok(new NotificacionPush[0]);
            return Ok(dao.TomarPendientes(endpoint));
        }

        // Envía una notificación de prueba al usuario actual
        // POST api/notificaciones/prueba
        [HttpPost, Route("prueba"), CustomAuthorize]
        public async Task<IHttpActionResult> Prueba()
        {
            var usuario = UsuarioActual();
            var destinos = dao.Suscripciones(usuario.Id);
            if (!destinos.Any())
                return Content(HttpStatusCode.NotFound, new { mensaje = "Este usuario no tiene navegadores suscritos" });

            int enviados = await WebPushService.Enviar(destinos, "Notificaciones activadas 🔔",
                $"Hola {usuario.Usuario}, así te avisaremos de tus pedidos y de libros nuevos.", "catalogo.html");
            return Ok(new { enviados });
        }

        // El administrador envía un aviso a todos o a un usuario
        // POST api/notificaciones/enviar
        [HttpPost, Route("enviar"), CustomAuthorize]
        public async Task<IHttpActionResult> Enviar(AvisoDTO aviso)
        {
            var usuario = UsuarioActual();
            if (usuario == null || usuario.Rol != "admin")
                return Content(HttpStatusCode.Forbidden, new { mensaje = "Solo los administradores pueden enviar avisos" });
            if (aviso == null || string.IsNullOrWhiteSpace(aviso.Titulo) || string.IsNullOrWhiteSpace(aviso.Cuerpo))
                return Content(HttpStatusCode.BadRequest, new { mensaje = "Escribe un título y un mensaje" });

            var destinos = dao.Suscripciones(aviso.UsuarioId);
            int enviados = await WebPushService.Enviar(destinos, aviso.Titulo.Trim(), aviso.Cuerpo.Trim(),
                                                       string.IsNullOrWhiteSpace(aviso.Url) ? "catalogo.html" : aviso.Url);
            return Ok(new { suscriptores = destinos.Count, enviados });
        }
    }
}
