using ApiLibro.Data;
using ApiLibro.Models;
using Microsoft.IdentityModel.Tokens;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Text;

namespace ApiLibro.Handlers
{
    // Valida un token JWT con las mismas reglas que CustomAuthorize,
    // pero se puede usar desde controladores MVC (vistas del servidor).
    public static class SesionHelper
    {
        private const string ClaveSecreta = "LIBREIRAJ4ZM1N+K4R3N+M1RI4M8C2026";

        // Devuelve el usuario dueño del token o null si no es válido
        public static Usuarios ValidarToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return null;

            token = token.Replace("Bearer ", "").Trim();

            try
            {
                var handler = new JwtSecurityTokenHandler();
                handler.ValidateToken(token, new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(ClaveSecreta)),
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ClockSkew = TimeSpan.Zero
                }, out SecurityToken tokenValidado);
            }
            catch
            {
                return null; // token alterado o expirado
            }

            // Sesión única: el token debe ser el activo en la base de datos
            var usuario = new UsuariosDAO().GetByToken(token);
            if (usuario == null || usuario.TokenActivo != token)
                return null;

            return usuario;
        }
    }
}
