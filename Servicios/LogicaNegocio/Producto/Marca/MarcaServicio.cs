using AccesoDatos;
using AccesoDatos.Entidades;
using Microsoft.EntityFrameworkCore;
using Servicios.Helpers.Sistema;
using Servicios.Helpers.Sistema.FiltrosConsulta;
using Servicios.LogicaNegocio.Articulo.Marca.DTO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Servicios.LogicaNegocio.Articulo.Marca
{
    public class MarcaServicio : IMarcaServicio
    {
        public EstadoOperacion Eliminar(long marcaId)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);

            var marcaEliminar = context.Marcas.FirstOrDefault(x => x.MarcaId == marcaId);


            if (marcaEliminar == null)
                throw new Exception("No se encontró la marca.");

            // Eliminación lógica
            marcaEliminar.EstaEliminado = true;

            context.SaveChanges();

            return new EstadoOperacion
            {
                Exitoso = true,
                Mensaje = $"La marca {marcaEliminar.Nombre} fue eliminada correctamente."
            };
        }

        public EstadoOperacion Insertar(MarcaDTO marcaDTO)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);

            if (context.Marcas.Any(p => p.Nombre == marcaDTO.Nombre))
                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = "Ya existe una marca con el mismo nombre"
                };

            var nuevaMarca = new AccesoDatos.Entidades.Marca
            {
                Nombre = marcaDTO.Nombre, // o marcaDTO.Descripcion si ese es el campo real
            };

            context.Marcas.Add(nuevaMarca);
            context.SaveChanges(); // Guarda en la DB

            return new EstadoOperacion
            {
                Exitoso = true,
                Mensaje = "Marca creada correctamente.",
                EntidadId = nuevaMarca.MarcaId
            }; // Devuelve el ID generado
        }

        public EstadoOperacion Modificar(MarcaDTO marcaDTO)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);

            var marcaEditar = context.Marcas.FirstOrDefault(x => x.MarcaId == marcaDTO.Id);

            if (marcaEditar == null)
            {
                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = "Marca no encontrada."
                };
            }

            bool marcaDuplicada = context.Marcas
                .Any(p => p.Nombre == marcaDTO.Nombre && p.Nombre != marcaEditar.Nombre);

            if (marcaDuplicada)
            {
                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = "Ya existe una marca con le mismo nombre."
                };
            }

            // Modificar los campos
            marcaEditar.Nombre = marcaDTO.Nombre;

            context.SaveChanges();

            return new EstadoOperacion
            {
                Exitoso = true,
                Mensaje = "Marca modificada correctamente.",
                EntidadId = marcaEditar.MarcaId
            };
        }



        public MarcaDTO ObtenerPorId(long marca)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);

            var marcaBusqueda = context.Marcas.FirstOrDefault(x => x.MarcaId == marca);

            if (marcaBusqueda == null)
                throw new Exception("No se encontró la marca.");

            return new MarcaDTO
            {
                Id = marcaBusqueda.MarcaId,
                Nombre = marcaBusqueda.Nombre
            };
        }

        public ResultadoPaginacion<MarcaDTO> ObtenerMarcas(FiltroConsulta filtros)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);

            string collation = "Latin1_General_CI_AI";

            var query = context.Marcas
                .AsNoTracking()
                .AsQueryable();

            // 🔴 ELIMINADOS / TODOS
            if (filtros.Bool2)
            {
                // 👉 todos
            }
            else if (filtros.Bool1)
            {
                // 👉 solo eliminados
                query = query.Where(x => x.EstaEliminado);
            }
            else
            {
                // 👉 solo activos
                query = query.Where(x => !x.EstaEliminado);
            }

            // 🔍 BUSQUEDA
            if (!string.IsNullOrWhiteSpace(filtros.TextoBuscar))
            {
                var texto = filtros.TextoBuscar.Trim();

                query = query.Where(x =>
                    x.Nombre != null &&
                    EF.Functions.Collate(x.Nombre, collation)
                        .Contains(texto));
            }

            // 📊 TOTAL
            var total = query.Count();

            // 🔴 PAGINACION
            var totalPaginas = (int)Math.Ceiling((double)total / filtros.PageSize);

            if (totalPaginas <= 0)
                totalPaginas = 1;

            if (filtros.Page > totalPaginas)
                filtros.Page = totalPaginas;

            if (filtros.Page < 1)
                filtros.Page = 1;

            // =========================================================
            // 🔽 ORDENAMIENTO GLOBAL
            // =========================================================

            switch (filtros.OrdenarPor)
            {
                case "Id":
                case "MarcaId":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => x.MarcaId)
                        : query.OrderByDescending(x => x.MarcaId);

                    break;

                case "Nombre":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => EF.Functions.Collate(x.Nombre, collation))
                               .ThenBy(x => x.MarcaId)
                        : query.OrderByDescending(x => EF.Functions.Collate(x.Nombre, collation))
                               .ThenBy(x => x.MarcaId);

                    break;

                case "EstaEliminado":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => x.EstaEliminado)
                               .ThenBy(x => x.MarcaId)
                        : query.OrderByDescending(x => x.EstaEliminado)
                               .ThenBy(x => x.MarcaId);

                    break;

                default:

                    // Orden predeterminado original.
                    query = query
                        .OrderBy(x => x.Nombre)
                        .ThenBy(x => x.MarcaId);

                    break;
            }

            // 📄 DATA
            var data = query
                .Skip((filtros.Page - 1) * filtros.PageSize)
                .Take(filtros.PageSize)
                .Select(x => new MarcaDTO
                {
                    Id = x.MarcaId,
                    Nombre = x.Nombre,
                    EstaEliminado = x.EstaEliminado,
                })
                .ToList();

            return new ResultadoPaginacion<MarcaDTO>
            {
                Items = data,
                TotalRegistros = total,
                Page = filtros.Page,
                PageSize = filtros.PageSize
            };
        }
    }
}
