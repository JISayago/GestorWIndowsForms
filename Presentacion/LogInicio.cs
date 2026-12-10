using System;
using System.IO;

namespace Presentacion
{
    /// <summary>
    /// Log mínimo del arranque (solo para diagnosticar cuelgues que no se
    /// reproducen con el debugger). Escribe en
    /// %ProgramData%\Stockeate\logs\inicio.log. Nunca lanza excepciones.
    /// </summary>
    internal static class LogInicio
    {
        private static readonly object _sync = new();

        private static string Ruta =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Stockeate", "logs", "inicio.log");

        public static void Escribir(string mensaje, Exception? ex = null)
        {
            try
            {
                lock (_sync)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Ruta)!);

                    File.AppendAllText(
                        Ruta,
                        $"{DateTime.Now:HH:mm:ss.fff} [T{Environment.CurrentManagedThreadId}] {mensaje}" +
                        (ex != null ? Environment.NewLine + ex : string.Empty) +
                        Environment.NewLine);
                }
            }
            catch
            {
                // el log nunca debe romper el arranque
            }
        }
    }
}
