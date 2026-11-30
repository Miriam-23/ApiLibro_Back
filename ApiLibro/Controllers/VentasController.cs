using ApiLibro.Data;
using ApiLibro.Models;
using ApiLibro.Handlers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using System.Web.Http.Cors;

namespace ApiLibro.Controllers
{
    [EnableCors(origins: "https://localhost:44367", headers: "*", methods: "*")]
    [CustomAuthorize]
    public class VentasController : ApiController
    {
        VentasDAO dao = new VentasDAO();
        
        // GET api/<controller>
        public IEnumerable<Ventas> Get() //devuelve la lista de todas las ventas registradas
        {
            //retorna la coleccion de ventas 
            return dao.GetAll();
        }

        // GET api/<controller>/5
        public Ventas Get(int id)//obtiene una venta especifica por medio del id
        {           
            return dao.GetById(id);
        }

        // POST api/<controller>
        /*public void Post(Ventas ventas)
        {
            dao.Insert(ventas);
            return;
        }*/

        
        [HttpPost]
        public IHttpActionResult Post(Ventas ventas)//se registra una nueva venta
        {
            dao.Insert(ventas);// se inserta la venta en la base de datos 

            // Notificación push al comprador (llega aunque haya cerrado la tienda)
            WebPushService.NotificarUsuario(ventas.UserId, "✅ Compra confirmada",
                $"Tu pedido #{ventas.CompraId} por {ventas.Total.ToString("C", new System.Globalization.CultureInfo("es-MX"))} se registró correctamente.",
                "historial.html");

            return Ok(ventas);// devuelve la confirmacion 
        }

        // PUT api/<controller>/5
        public void Put(int id, [FromBody] string value)
        {
        }

        // DELETE api/<controller>/5
        public void Delete(int id)
        {
        }
    }
}