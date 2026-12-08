using System.Diagnostics;
using System.Text;
using static VibranceCM.Core.Monitoring.NativeMethods;

namespace VibranceCM.Core.Monitoring;

internal static class ProcessNames
{
    /// <summary>
    /// Nome do .exe a partir da lista de processos do sistema (NtQuerySystemInformation).
    /// Não abre um handle para o processo, então não encosta no jogo.
    /// </summary>
    public static string? TryGetExecutableName(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.ProcessName + ".exe";
        }
        catch (ArgumentException)
        {
            return null; // processo já terminou
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Nome sem a extensão ".exe", para comparar o nome vindo da lista de processos
    /// (que só tira ".exe": "soffice.bin" continua "soffice.bin") com o nome salvo na regra.
    /// </summary>
    public static string Normalize(string fileName) =>
        fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? fileName[..^4] : fileName;

    /// <summary>
    /// Caminho completo do .exe. Abre o processo com o acesso mínimo do Windows,
    /// por isso só é usado quando o usuário pede (na lista de programas abertos), nunca no monitoramento.
    /// </summary>
    public static string? TryGetExecutablePath(int pid)
    {
        IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return null;
        try
        {
            var buffer = new StringBuilder(1024);
            int size = buffer.Capacity;
            return QueryFullProcessImageName(process, 0, buffer, ref size) ? buffer.ToString() : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }
}
