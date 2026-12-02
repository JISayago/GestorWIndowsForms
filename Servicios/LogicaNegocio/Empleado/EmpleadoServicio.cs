using AccesoDatos;
using AccesoDatos.Config;
using AccesoDatos.Entidades;
using Microsoft.EntityFrameworkCore;
using Servicios.Helpers.Empleado;
using Servicios.Helpers.Producto;
using Servicios.Helpers.Sistema;
using Servicios.Helpers.Sistema.FiltrosConsulta;
using Servicios.LogicaNegocio.Empleado.DTO;
using Servicios.LogicaNegocio.PantallaPrincipal.DTO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Servicios.LogicaNegocio.Empleado
{
    public class EmpleadoServicio : IEmpleadoServicio
    {

        
        public EstadoOperacion Eliminar(long empleadoId)
        {
            var context = new GestorContextDBFactory().CreateDbContext(null);
            var empleadoEliminar = context.Empleados
                    .Include(e => e.Persona)
                    .FirstOrDefault(x => x.PersonaId == empleadoId);

                if (empleadoEliminar == null || empleadoEliminar.Persona.EstaEliminado) throw new Exception($" No se encontro el Empleado: {empleadoEliminar.Persona}");

                empleadoEliminar.Persona.EstaEliminado = true;

                context.SaveChanges();
            return new EstadoOperacion
            {
                Exitoso = true,
                Mensaje = $"El empleado {empleadoEliminar.Persona.Nombre} {empleadoEliminar.Persona.Apellido} fue eliminado correctamente."
            };
        }

        public EstadoOperacion Insertar(EmpleadoDTO empleadoDto)
        {
            var context = new GestorContextDBFactory().CreateDbContext(null);

            if (context.Personas.Any(p => p.Dni == empleadoDto.Dni))
                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = "Ya existe una persona con el mismo DNI."
                };
            if (empleadoDto.Dni.Count() > 15)
                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = "El DNI no puede tener más de 15 caracteres."
                };

            var tel = "0000000000";
            var cuil = empleadoDto.Dni;
            var mail = "Sin asignar";
            var dir = "Sin asignar";
            var persona = new Persona
            {
                Nombre = empleadoDto.Nombre,
                Apellido = empleadoDto.Apellido,
                Dni = empleadoDto.Dni,
                Cuil = string.IsNullOrEmpty(empleadoDto.Cuil) ? cuil : empleadoDto.Cuil,
                Telefono = string.IsNullOrEmpty(empleadoDto.Telefono) ? tel : empleadoDto.Telefono,
                Telefono2 = string.IsNullOrEmpty(empleadoDto.Telefono2) ? tel : empleadoDto.Telefono2,
                Email = string.IsNullOrEmpty(empleadoDto.Email) ? mail : empleadoDto.Email,
                Direccion = string.IsNullOrEmpty(empleadoDto.Direccion) ? dir : empleadoDto.Direccion,
                EstaEliminado = false,
                FechaNacimiento = empleadoDto.FechaNacimiento
            };

            context.Personas.Add(persona);
            context.SaveChanges();

            var empleado = new AccesoDatos.Entidades.Empleado
            {
                PersonaId = persona.PersonaId,
                Legajo = string.IsNullOrEmpty(empleadoDto.Legajo) ? cuil : empleadoDto.Legajo,
                FechaIngreso = empleadoDto.FechaIngreso,
                Estado = (int)EstadoEmpleado.SinUsuario,
                Username = null,
                Pass = null,
                UsuarioEstaHabilitado = false
            };

            context.Empleados.Add(empleado);
            context.SaveChanges();
            return new EstadoOperacion
            {
                Exitoso = true,
                Mensaje = "Empleado creado correctamente.",
                EntidadId = empleado.PersonaId
            };

        }

        public EstadoOperacion Modificar(EmpleadoDTO empleadoDto, long? empleadoId)
        {
            var context = new GestorContextDBFactory().CreateDbContext(null);

            var empleadoEditar = context.Empleados
                .Include(e => e.Persona)
                .FirstOrDefault(x => x.PersonaId == empleadoId);

            if (empleadoEditar == null)
            {
                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = "Empleado no encontrado."
                };
            }

            bool dniDuplicado = context.Personas
                .Any(p => p.Dni == empleadoDto.Dni && p.PersonaId != empleadoEditar.PersonaId);

            if (dniDuplicado)
            {
                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = "Ya existe una persona con el mismo DNI."
                };
            }

            var persona = empleadoEditar.Persona;
            persona.Nombre = empleadoDto.Nombre;
            persona.Apellido = empleadoDto.Apellido;
            persona.Dni = empleadoDto.Dni;
            persona.Cuil = empleadoDto.Cuil;
            persona.Telefono = empleadoDto.Telefono;
            persona.Telefono2 = empleadoDto.Telefono2;
            persona.Email = empleadoDto.Email;
            persona.Direccion = empleadoDto.Direccion;
            persona.EstaEliminado = empleadoDto.EstaEliminado;
            persona.FechaNacimiento = empleadoDto.FechaNacimiento;

            empleadoEditar.Legajo = empleadoDto.Legajo;
            empleadoEditar.FechaIngreso = empleadoDto.FechaIngreso;
            empleadoEditar.FechaEgreso = empleadoDto.FechaEgreso;
            empleadoEditar.UsuarioEstaHabilitado = empleadoDto.UsuarioEstaHabilitado;


            
            context.SaveChanges();

            return new EstadoOperacion
            {
                Exitoso = true,
                Mensaje = "Empleado modificado correctamente.",
                EntidadId = empleadoEditar.PersonaId
            };
        }

        public EmpleadoDTO ObtenerEmpleadoPorId(long personaId)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);
            var empleado = context.Empleados
                 .AsNoTracking()
                 .Include(e => e.Persona)
                 .Where(e => e.Persona != null && e.PersonaId == personaId && !e.Persona.EstaEliminado)
                 .Select(e => new EmpleadoDTO
                 {
                     PersonaId = e.PersonaId,
                     Nombre = e.Persona.Nombre,
                     Apellido = e.Persona.Apellido,
                     Dni = e.Persona.Dni,
                     Cuil = e.Persona.Cuil,
                     Telefono = e.Persona.Telefono,
                     Telefono2 = e.Persona.Telefono2,
                     Email = e.Persona.Email,
                     Direccion = e.Persona.Direccion,
                     FechaNacimiento = e.Persona.FechaNacimiento,
                     EstaEliminado = e.Persona.EstaEliminado,
                     Legajo = e.Legajo,
                     FechaIngreso = e.FechaIngreso,
                     FechaEgreso = e.FechaEgreso,
                     Estado = e.Estado,
                     Username = e.Username,
                     Pass = e.Pass,
                     UsuarioEstaHabilitado = e.UsuarioEstaHabilitado
                 })
                 .FirstOrDefault();
            return empleado;
        }

        public ResultadoPaginacion<EmpleadoDTO> ObtenerEmpleados(FiltroConsulta filtros)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);
            string collation = "Latin1_General_CI_AI";
            var query = context.Empleados
                .AsNoTracking()
                .Include(e => e.Persona)
                .Where(e => e.Persona != null)
                .AsQueryable();

            // =========================================================
            // 🔴 ELIMINADOS / INHABILITADOS / SIN PASS
            // =========================================================

            if (filtros.Bool2)
            {
                // SOLO empleados sin contraseña
                query = query.Where(e =>
                    (string.IsNullOrWhiteSpace(e.Pass) || e.Estado == (int)EstadoEmpleado.SinPass)&& !string.IsNullOrWhiteSpace(e.Username));
            }
            else if (filtros.Bool1)
            {
                // Eliminados o inhabilitados
                query = query.Where(e =>
                    e.Persona.EstaEliminado ||
                    e.Estado == (int)EstadoEmpleado.Inhablitado);
            }
            else
            {
                // NORMAL
                query = query.Where(e =>
                    !e.Persona.EstaEliminado &&
                    e.Estado != (int)EstadoEmpleado.Inhablitado);
            }

            // =========================================================
            // 🔍 BUSQUEDA
            // =========================================================

            if (!string.IsNullOrWhiteSpace(filtros.TextoBuscar))
            {
                var texto = filtros.TextoBuscar.Trim();

                switch (filtros.Filtro1?.ToString())
                {
                    case "ApyNom":

                        query = query.Where(e =>
                            (e.Persona.Nombre != null &&
                             EF.Functions.Collate(e.Persona.Nombre, collation).Contains(texto))
                            ||
                            (e.Persona.Apellido != null &&
                             EF.Functions.Collate(e.Persona.Apellido, collation).Contains(texto)));

                        break;

                    case "Legajo":

                        // ⚠️ OJO: esto puede no traducirse bien a SQL
                        query = query.Where(e =>
                            EF.Functions.Collate(e.Legajo.ToString(), collation)
                                .Contains(texto));

                        break;

                    case "Usuario":

                        query = query.Where(e =>
                            e.Username != null &&
                            EF.Functions.Collate(e.Username, collation)
                                .Contains(texto));

                        break;

                    case "Dni":

                        query = query.Where(e =>
                            e.Persona.Dni != null &&
                            EF.Functions.Collate(e.Persona.Dni, collation)
                                .Contains(texto));

                        break;

                    default:

                        query = query.Where(e =>
                            (e.Persona.Nombre != null &&
                             EF.Functions.Collate(e.Persona.Nombre, collation).Contains(texto))
                            ||
                            (e.Persona.Apellido != null &&
                             EF.Functions.Collate(e.Persona.Apellido, collation).Contains(texto)));

                        break;
                }
            }
            // =========================================================
            // 📌 FILTRO ESTADO (cbx2)
            // =========================================================

            if (!string.IsNullOrWhiteSpace(filtros.Filtro2?.ToString()))
            {
                if (int.TryParse(filtros.Filtro2.ToString(), out int estado))
                {
                    switch ((EstadoEmpleado)estado)
                    {
                        case EstadoEmpleado.Habilitado:

                            query = query.Where(e =>
                                e.Estado == (int)EstadoEmpleado.Habilitado);

                            break;

                        case EstadoEmpleado.Inhablitado:

                            query = query.Where(e =>
                                e.Estado == (int)EstadoEmpleado.Inhablitado);

                            break;

                        case EstadoEmpleado.SinPass:

                            query = query.Where(e =>
                                string.IsNullOrWhiteSpace(e.Pass));

                            break;
                    }
                }
            }

            // =========================================================
            // 📅 TIPO FECHA (cbx3)
            // =========================================================

            var tipoFecha = filtros.Filtro3?.ToString();

            // =========================================================
            // 📅 FILTRO FECHAS
            // =========================================================

            if (filtros.FechaDesde.HasValue || filtros.FechaHasta.HasValue)
            {
                if (tipoFecha == "Egreso")
                {
                    query = query.Where(e => e.FechaEgreso.HasValue);

                    if (filtros.FechaDesde.HasValue)
                    {
                        query = query.Where(e =>
                            e.FechaEgreso.Value >= filtros.FechaDesde.Value);
                    }

                    if (filtros.FechaHasta.HasValue)
                    {
                        var hasta = filtros.FechaHasta.Value.AddDays(1);

                        query = query.Where(e =>
                            e.FechaEgreso.Value < hasta);
                    }
                }
                else
                {
                    // DEFAULT = Ingreso

                    if (filtros.FechaDesde.HasValue)
                    {
                        query = query.Where(e =>
                            e.FechaIngreso >= filtros.FechaDesde.Value);
                    }

                    if (filtros.FechaHasta.HasValue)
                    {
                        var hasta = filtros.FechaHasta.Value.AddDays(1);

                        query = query.Where(e =>
                            e.FechaIngreso < hasta);
                    }
                }
            }

            // =========================================================
            // 📊 TOTAL
            // =========================================================

            var total = query.Count();

            // =========================================================
            // 📄 PAGINACION
            // =========================================================

            var totalPaginas =
                (int)Math.Ceiling((double)total / filtros.PageSize);

            if (totalPaginas <= 0)
                totalPaginas = 1;

            if (filtros.Page > totalPaginas)
                filtros.Page = totalPaginas;

            if (filtros.Page < 1)
                filtros.Page = 1;

            // =========================================================
            // 📌 ORDENAMIENTO GLOBAL
            // =========================================================

            switch (filtros.OrdenarPor)
            {
                case "PersonaId":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => e.PersonaId)
                        : query.OrderByDescending(e => e.PersonaId);

                    break;

                case "Nombre":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Persona.Nombre, collation))
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Persona.Nombre, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Apellido":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Persona.Apellido, collation))
                               .ThenBy(e => e.Persona.Nombre)
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Persona.Apellido, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "ApyNom":
                case "NombreCompleto":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Persona.Apellido, collation))
                               .ThenBy(e => EF.Functions.Collate(e.Persona.Nombre, collation))
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Persona.Apellido, collation))
                               .ThenByDescending(e => EF.Functions.Collate(e.Persona.Nombre, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Dni":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Persona.Dni, collation))
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Persona.Dni, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Cuil":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Persona.Cuil, collation))
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Persona.Cuil, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Telefono":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Persona.Telefono, collation))
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Persona.Telefono, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Telefono2":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Persona.Telefono2, collation))
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Persona.Telefono2, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Email":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Persona.Email, collation))
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Persona.Email, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Direccion":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Persona.Direccion, collation))
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Persona.Direccion, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "FechaNacimiento":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => e.Persona.FechaNacimiento)
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => e.Persona.FechaNacimiento)
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Legajo":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => e.Legajo)
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => e.Legajo)
                               .ThenBy(e => e.PersonaId);

                    break;

                case "FechaIngreso":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => e.FechaIngreso)
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => e.FechaIngreso)
                               .ThenBy(e => e.PersonaId);

                    break;

                case "FechaEgreso":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => e.FechaEgreso)
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => e.FechaEgreso)
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Estado":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => e.Estado)
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => e.Estado)
                               .ThenBy(e => e.PersonaId);

                    break;

                case "EstadoDescripcion":

                    query = filtros.Ascendente
                        ? query.OrderBy(e =>
                            e.Estado == (int)EstadoEmpleado.Habilitado ? "Habilitado" :
                            e.Estado == (int)EstadoEmpleado.Inhablitado ? "Inhablitado" :
                            e.Estado == (int)EstadoEmpleado.SinPass ? "SinPass" : "")
                            .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e =>
                            e.Estado == (int)EstadoEmpleado.Habilitado ? "Habilitado" :
                            e.Estado == (int)EstadoEmpleado.Inhablitado ? "Inhablitado" :
                            e.Estado == (int)EstadoEmpleado.SinPass ? "SinPass" : "")
                            .ThenBy(e => e.PersonaId);

                    break;

                case "Username":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => EF.Functions.Collate(e.Username, collation))
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => EF.Functions.Collate(e.Username, collation))
                               .ThenBy(e => e.PersonaId);

                    break;

                case "Pass":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => e.Pass)
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => e.Pass)
                               .ThenBy(e => e.PersonaId);

                    break;

                case "UsuarioEstaHabilitado":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => e.UsuarioEstaHabilitado)
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => e.UsuarioEstaHabilitado)
                               .ThenBy(e => e.PersonaId);

                    break;

                case "EstaEliminado":

                    query = filtros.Ascendente
                        ? query.OrderBy(e => e.Persona.EstaEliminado)
                               .ThenBy(e => e.PersonaId)
                        : query.OrderByDescending(e => e.Persona.EstaEliminado)
                               .ThenBy(e => e.PersonaId);

                    break;

                default:

                    // Orden predeterminado original.
                    query = query
                        .OrderBy(e => e.Persona.Apellido)
                        .ThenBy(e => e.Persona.Nombre)
                        .ThenBy(e => e.PersonaId);

                    break;
            }

            // =========================================================
            // 📦 DATA
            // =========================================================

            var data = query
                .Skip((filtros.Page - 1) * filtros.PageSize)
                .Take(filtros.PageSize)
                .AsEnumerable()
                .Select(e => new EmpleadoDTO
                {
                    PersonaId = e.PersonaId,

                    Nombre = e.Persona.Nombre,
                    Apellido = e.Persona.Apellido,
                    Dni = e.Persona.Dni,
                    Cuil = e.Persona.Cuil,
                    Telefono = e.Persona.Telefono,
                    Telefono2 = e.Persona.Telefono2,
                    Email = e.Persona.Email,
                    Direccion = e.Persona.Direccion,
                    FechaNacimiento = e.Persona.FechaNacimiento,
                    EstaEliminado = e.Persona.EstaEliminado,

                    Legajo = e.Legajo,
                    FechaIngreso = e.FechaIngreso,
                    FechaEgreso = e.FechaEgreso,

                    Estado = e.Estado,
                    EstadoDescripcion = ((EstadoEmpleado)e.Estado).ToString(),

                    Username = e.Username,
                    Pass = e.Pass,
                    UsuarioEstaHabilitado = e.UsuarioEstaHabilitado
                })
                .ToList();

            // =========================================================
            // RESULTADO
            // =========================================================

            return new ResultadoPaginacion<EmpleadoDTO>
            {
                Items = data,
                TotalRegistros = total,
                Page = filtros.Page,
                PageSize = filtros.PageSize
            };
        }

        public DatosTurnoDTO ObtenerDatosPanelPrincipal(long usuarioId)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);

            var datosTurno = context.Empleados
                .AsNoTracking()
                .Include(e => e.Sesiones)
                .Where(e => e.PersonaId == usuarioId)
                .Select(e => new DatosTurnoDTO
                {
                    UsuarioId = e.PersonaId,
                    UsuarioLogeado = $"{e.Username}",
                    HoraIngresoUsuario = e.Sesiones
                        .Where(s => s.FechaLogout == null)
                        .Select(s => s.FechaLogin)
                        .FirstOrDefault()
                }).FirstOrDefault();
        
            return datosTurno;
        }
    }
}