using System;

namespace ApiLibro.Models
{
    // Suscripción Push de un navegador (la genera PushManager.subscribe en el cliente)
    public class PushSuscripcion
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Endpoint { get; set; }   // URL del servicio push (FCM, Mozilla, etc.)
        public string P256dh { get; set; }     // llave pública del navegador
        public string Auth { get; set; }       // secreto de autenticación
        public DateTime Fecha { get; set; }
    }

    // Mensaje que se entrega al Service Worker cuando llega el aviso push
    public class NotificacionPush
    {
        public int Id { get; set; }
        public string Titulo { get; set; }
        public string Cuerpo { get; set; }
        public string Url { get; set; }
        public DateTime Fecha { get; set; }
    }

    // Datos que manda el navegador al suscribirse
    public class SuscripcionDTO
    {
        public string Endpoint { get; set; }
        public SuscripcionKeysDTO Keys { get; set; }
    }

    public class SuscripcionKeysDTO
    {
        public string P256dh { get; set; }
        public string Auth { get; set; }
    }

    // Aviso enviado por un administrador
    public class AvisoDTO
    {
        public string Titulo { get; set; }
        public string Cuerpo { get; set; }
        public string Url { get; set; }
        public int? UsuarioId { get; set; }   // null = a todos
    }
}
