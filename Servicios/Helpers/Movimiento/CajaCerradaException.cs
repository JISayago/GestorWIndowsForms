using System;

namespace Servicios.Helpers.Movimiento
{
    /// <summary>
    /// Se lanza cuando se intenta registrar una operación (venta, gasto, movimiento de cuenta corriente,
    /// cancelación...) y no hay una caja abierta. Ninguna operación que genere movimientos puede hacerse sin caja.
    /// </summary>
    public class CajaCerradaException : Exception
    {
        public const string MensajePorDefecto =
            "No hay una caja abierta. Abrí una caja para poder registrar la operación.";

        public CajaCerradaException() : base(MensajePorDefecto)
        {
        }

        public CajaCerradaException(string mensaje) : base(mensaje)
        {
        }
    }
}
