using ApiLibro.Data;
using ApiLibro.Models;
using ApiLibro.Handlers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Web;
using System.Web.Hosting;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using System.Web.Http.Cors;



namespace ApiLibro.Controllers
{
    //habilita cors y permite que el frontend consuma la api
    [EnableCors(origins: "https://localhost:44367", headers: "*", methods: "*")]
    [CustomAuthorize]
    public class LibroController : ApiController
    {
        // Se crea una instancia del DAO para acceder a la base de datos
        LibroDAO dao = new LibroDAO();

        // Usuario dueño del token (CustomAuthorize ya validó que la sesión es válida)
        private Usuarios UsuarioActual()
        {
            var token = Request.Headers.Authorization?.Parameter;
            return string.IsNullOrEmpty(token) ? null : new UsuariosDAO().GetByToken(token);
        }

        private bool EsAdmin()
        {
            var u = UsuarioActual();
            return u != null && u.Rol == "admin";
        }

        // Reglas de negocio para guardar un libro; devuelve el error o null
        private static string Validar(Libro libro)
        {
            if (libro == null) return "No se recibieron datos del libro";
            if (string.IsNullOrWhiteSpace(libro.Titulo)) return "El título es obligatorio";
            if (string.IsNullOrWhiteSpace(libro.Autor)) return "El autor es obligatorio";
            if (libro.Precio <= 0) return "El precio debe ser mayor a 0";
            if (libro.Stock < 0) return "El stock no puede ser negativo";
            return null;
        }

        // CONSULTAR TODOS  GET api/libro
        public IEnumerable<Libro> Get()
        {
            return dao.GetAll();
        }

        // CONSULTAR UNO  GET api/libro/5
        public IHttpActionResult Get(int id)
        {
            var libro = dao.GetById(id);
            if (libro == null) return NotFound();
            return Ok(libro);
        }

        // REGISTRAR  POST api/libro   (solo admin)
        public IHttpActionResult Post(Libro libro)
        {
            if (!EsAdmin())
                return Content(HttpStatusCode.Forbidden, new { mensaje = "Solo los administradores pueden registrar libros" });

            var error = Validar(libro);
            if (error != null) return Content(HttpStatusCode.BadRequest, new { mensaje = error });

            // Si no se subió portada se guarda vacío (evita parámetro NULL en SQL)
            if (libro.Imagen == null) libro.Imagen = "";
            libro.Titulo = libro.Titulo.Trim();
            libro.Autor = libro.Autor.Trim();
            dao.Insert(libro);

            // Notificación push a todos los suscriptores
            WebPushService.NotificarTodos("📚 Nuevo libro en Fantasy",
                $"«{libro.Titulo}» de {libro.Autor} ya está disponible por {libro.Precio:C}.", "catalogo.html");

            return Ok(new { mensaje = "Libro registrado" });
        }

        // MODIFICAR  PUT api/libro/5
        //  - admin: puede cambiar todos los datos
        //  - cliente: solo se permite descontar stock (al pagar su compra)
        public IHttpActionResult Put(int id, Libro libro)
        {
            var actual = dao.GetById(id);
            if (actual == null) return NotFound();
            if (libro == null) return Content(HttpStatusCode.BadRequest, new { mensaje = "No se recibieron datos" });

            if (EsAdmin())
            {
                var error = Validar(libro);
                if (error != null) return Content(HttpStatusCode.BadRequest, new { mensaje = error });

                libro.Id = id;
                libro.Titulo = libro.Titulo.Trim();
                libro.Autor = libro.Autor.Trim();
                // Si no se envía portada nueva se conserva la anterior
                if (string.IsNullOrEmpty(libro.Imagen)) libro.Imagen = actual.Imagen;
                dao.Update(id, libro);
                return Ok(dao.GetById(id)); // se devuelve el libro ya guardado
            }

            if (libro.Stock < 0 || libro.Stock > actual.Stock)
                return Content(HttpStatusCode.Forbidden, new { mensaje = "No tienes permiso para modificar este libro" });

            dao.UpdateStock(id, libro.Stock);
            return Ok(dao.GetById(id));
        }

        // ELIMINAR  DELETE api/libro/5   (solo admin)
        public IHttpActionResult Delete(int id)
        {
            if (!EsAdmin())
                return Content(HttpStatusCode.Forbidden, new { mensaje = "Solo los administradores pueden eliminar libros" });
            if (dao.GetById(id) == null) return NotFound();

            try
            {
                dao.Delete(id);
            }
            catch (System.Data.SqlClient.SqlException)
            {
                // El libro está ligado a carritos o al historial (llave foránea)
                return Content(HttpStatusCode.Conflict,
                    new { mensaje = "No se puede eliminar: el libro tiene compras o carritos asociados" });
            }
            return Ok(new { mensaje = "Libro eliminado" });
        }

        // =====================================================================
        // SUBIR PORTADA  POST api/libro/imagen   (multipart/form-data, campo "imagen")
        // Guarda el archivo en ~/uploads y devuelve la ruta para guardarla en Libros.Imagen
        // =====================================================================
        [HttpPost]
        [Route("api/libro/imagen")]
        public IHttpActionResult SubirImagen()
        {
            // Solo administradores
            var token = Request.Headers.Authorization?.Parameter;
            var usuario = new UsuariosDAO().GetByToken(token);
            if (usuario == null || usuario.Rol != "admin")
                return Content(HttpStatusCode.Forbidden, new { mensaje = "Solo los administradores pueden subir imágenes" });

            var peticion = HttpContext.Current.Request;
            if (peticion.Files.Count == 0)
                return BadRequest("No se recibió ninguna imagen");

            HttpPostedFile archivo = peticion.Files["imagen"] ?? peticion.Files[0];

            // Tipos permitidos -> extensión que se usará (no se confía en el nombre original)
            var permitidos = new Dictionary<string, string>
            {
                { "image/jpeg", ".jpg" },
                { "image/png",  ".png" },
                { "image/webp", ".webp" }
            };
            if (!permitidos.ContainsKey(archivo.ContentType))
                return BadRequest("Formato no permitido. Usa JPG, PNG o WEBP");

            const int maxBytes = 3 * 1024 * 1024; // 3 MB
            if (archivo.ContentLength == 0 || archivo.ContentLength > maxBytes)
                return BadRequest("La imagen debe pesar menos de 3 MB");

            // Nombre único para evitar sobrescribir portadas
            string nombre = Guid.NewGuid().ToString("N").Substring(0, 16) + permitidos[archivo.ContentType];
            string carpeta = HostingEnvironment.MapPath("~/uploads");
            Directory.CreateDirectory(carpeta);
            archivo.SaveAs(Path.Combine(carpeta, nombre));

            // Ruta pública: https://localhost:44367/uploads/<nombre>
            return Ok(new { ruta = "/uploads/" + nombre });
        }
    }
}