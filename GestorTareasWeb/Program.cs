namespace GestorTareasWeb
{
    public class Program
    {
        private static readonly string[] PrioridadesValidas = ["Baja", "Media", "Alta"];

        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            var app = builder.Build();

            app.UseDefaultFiles();
            app.UseStaticFiles();

            var usuarios = new List<UsuarioItem>
            {
                new UsuarioItem("admin", "1234")
            };
            var tareas = new List<TareaItem>();
            var siguienteId = 1;
            var candado = new object();

            app.MapPost("/api/registro", (AuthRequest entrada) =>
            {
                var usuario = entrada.Usuario?.Trim() ?? "";
                var password = entrada.Password?.Trim() ?? "";

                if (string.IsNullOrEmpty(usuario) || string.IsNullOrEmpty(password))
                {
                    return Results.BadRequest(new { mensaje = "Debe completar usuario y contrasena." });
                }

                if (usuario.Length < 4 || usuario.Length > 20)
                {
                    return Results.BadRequest(new { mensaje = "El usuario debe tener entre 4 y 20 caracteres." });
                }

                if (password.Length < 4 || password.Length > 20)
                {
                    return Results.BadRequest(new { mensaje = "La contrasena debe tener entre 4 y 20 caracteres." });
                }

                lock (candado)
                {
                    var existe = usuarios.Any(u => u.Usuario.Equals(usuario, StringComparison.OrdinalIgnoreCase));
                    if (existe)
                    {
                        return Results.Conflict(new { mensaje = "El nombre de usuario ya esta registrado." });
                    }

                    usuarios.Add(new UsuarioItem(usuario, password));
                    return Results.Created($"/api/usuarios/{usuario}", new { usuario = usuario, mensaje = "Usuario registrado correctamente." });
                }
            });

            app.MapPost("/api/login", (AuthRequest entrada) =>
            {
                var usuario = entrada.Usuario?.Trim() ?? "";
                var password = entrada.Password?.Trim() ?? "";

                if (string.IsNullOrEmpty(usuario) || string.IsNullOrEmpty(password))
                {
                    return Results.BadRequest(new { mensaje = "Debe completar usuario y contrasena." });
                }

                if (usuario.Length < 4 || usuario.Length > 20)
                {
                    return Results.BadRequest(new { mensaje = "El usuario debe tener entre 4 y 20 caracteres." });
                }

                if (password.Length < 4 || password.Length > 20)
                {
                    return Results.BadRequest(new { mensaje = "La contrasena debe tener entre 4 y 20 caracteres." });
                }

                lock (candado)
                {
                    var valido = usuarios.Any(u =>
                        u.Usuario.Equals(usuario, StringComparison.OrdinalIgnoreCase) &&
                        u.Password == password);

                    if (!valido)
                    {
                        return Results.Unauthorized();
                    }

                    return Results.Ok(new { usuario = usuario });
                }
            });

            app.MapPost("/api/cambiar-password", (CambiarPasswordRequest entrada) =>
            {
                var usuario = entrada.Usuario?.Trim() ?? "";
                var passwordActual = entrada.PasswordActual ?? "";
                var nuevaPassword = entrada.NuevaPassword ?? "";
                var confirmarPassword = entrada.ConfirmarPassword ?? "";

                if (string.IsNullOrWhiteSpace(usuario))
                {
                    return Results.BadRequest(new { mensaje = "No se identifico el usuario autenticado." });
                }

                if (string.IsNullOrWhiteSpace(passwordActual) || string.IsNullOrWhiteSpace(nuevaPassword) || string.IsNullOrWhiteSpace(confirmarPassword))
                {
                    return Results.BadRequest(new { mensaje = "Debe completar todos los campos de contrasena." });
                }

                if (nuevaPassword != confirmarPassword)
                {
                    return Results.BadRequest(new { mensaje = "La nueva contrasena y su confirmacion no coinciden." });
                }

                if (nuevaPassword.Length < 4 || nuevaPassword.Length > 20)
                {
                    return Results.BadRequest(new { mensaje = "La nueva contrasena debe tener entre 4 y 20 caracteres." });
                }

                lock (candado)
                {
                    var indice = usuarios.FindIndex(u => u.Usuario.Equals(usuario, StringComparison.OrdinalIgnoreCase));
                    if (indice == -1)
                    {
                        return Results.NotFound(new { mensaje = "Usuario no encontrado." });
                    }

                    if (usuarios[indice].Password != passwordActual)
                    {
                        return Results.BadRequest(new { mensaje = "La contrasena actual es incorrecta." });
                    }

                    usuarios[indice] = usuarios[indice] with { Password = nuevaPassword };
                    return Results.Ok(new { mensaje = "Contrasena actualizada correctamente." });
                }
            });

            app.MapGet("/api/tareas", () =>
            {
                lock (candado)
                {
                    return Results.Ok(tareas);
                }
            });

            app.MapPost("/api/tareas", (CrearTareaRequest entrada) =>
            {
                var titulo = entrada.Titulo?.Trim() ?? "";
                var descripcion = entrada.Descripcion?.Trim() ?? "";
                var prioridadNormalizada = NormalizarPrioridad(entrada.Prioridad, usarDefecto: true);

                if (string.IsNullOrWhiteSpace(titulo))
                {
                    return Results.BadRequest(new { mensaje = "El titulo es obligatorio." });
                }

                if (titulo.Length < 3 || titulo.Length > 60)
                {
                    return Results.BadRequest(new { mensaje = "El titulo debe tener entre 3 y 60 caracteres." });
                }

                if (prioridadNormalizada is null)
                {
                    return Results.BadRequest(new { mensaje = "La prioridad debe ser Baja, Media o Alta." });
                }

                lock (candado)
                {
                    var nuevaTarea = new TareaItem(
                        siguienteId++,
                        titulo,
                        descripcion,
                        false,
                        prioridadNormalizada
                    );
                    tareas.Add(nuevaTarea);
                    return Results.Created($"/api/tareas/{nuevaTarea.Id}", nuevaTarea);
                }
            });

            app.MapPut("/api/tareas/{id:int}", (int id, ActualizarTareaRequest entrada) =>
            {
                lock (candado)
                {
                    var indice = tareas.FindIndex(t => t.Id == id);
                    if (indice == -1)
                    {
                        return Results.NotFound(new { mensaje = $"No se encontro la tarea con id {id}." });
                    }

                    var actual = tareas[indice];
                    var nuevoTitulo = entrada.Titulo is null ? actual.Titulo : entrada.Titulo.Trim();

                    if (string.IsNullOrWhiteSpace(nuevoTitulo) || nuevoTitulo.Length < 3 || nuevoTitulo.Length > 60)
                    {
                        return Results.BadRequest(new { mensaje = "El titulo debe tener entre 3 y 60 caracteres." });
                    }

                    var nuevaPrioridad = actual.Prioridad;
                    if (entrada.Prioridad is not null)
                    {
                        var validada = NormalizarPrioridad(entrada.Prioridad, usarDefecto: false);
                        if (validada is null)
                        {
                            return Results.BadRequest(new { mensaje = "La prioridad debe ser Baja, Media o Alta." });
                        }
                        nuevaPrioridad = validada;
                    }

                    var tareaActualizada = actual with
                    {
                        Titulo = nuevoTitulo,
                        Descripcion = entrada.Descripcion is null ? actual.Descripcion : entrada.Descripcion.Trim(),
                        Completada = entrada.Completada ?? actual.Completada,
                        Prioridad = nuevaPrioridad
                    };

                    tareas[indice] = tareaActualizada;
                    return Results.Ok(tareaActualizada);
                }
            });

            app.MapDelete("/api/tareas/{id:int}", (int id) =>
            {
                lock (candado)
                {
                    var indice = tareas.FindIndex(t => t.Id == id);
                    if (indice == -1)
                    {
                        return Results.NotFound(new { mensaje = $"No se encontro la tarea con id {id}." });
                    }

                    tareas.RemoveAt(indice);
                    return Results.Ok(new { mensaje = $"Tarea #{id} eliminada." });
                }
            });

            app.Run();
        }

        private static string? NormalizarPrioridad(string? prioridad, bool usarDefecto)
        {
            if (string.IsNullOrWhiteSpace(prioridad))
            {
                return usarDefecto ? "Media" : null;
            }

            return PrioridadesValidas.FirstOrDefault(p =>
                p.Equals(prioridad.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }

    public record UsuarioItem(string Usuario, string Password);

    public record AuthRequest(string? Usuario, string? Password);

    public record CambiarPasswordRequest(string? Usuario, string? PasswordActual, string? NuevaPassword, string? ConfirmarPassword);

    public record CrearTareaRequest(string? Titulo, string? Descripcion, string? Prioridad);

    public record ActualizarTareaRequest(string? Titulo, string? Descripcion, bool? Completada, string? Prioridad);

    public record TareaItem(int Id, string Titulo, string Descripcion, bool Completada, string Prioridad = "Media");
}