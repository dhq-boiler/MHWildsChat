using System.Diagnostics;

namespace MHWildsChat.Services
{
    public interface IProcessService
    {
        Process? FindMonsterHunterProcess();
        int? GetProcessId();
    }

    public class ProcessService : IProcessService
    {
        private const string ProcessName = "MonsterHunterWilds";

        public Process? FindMonsterHunterProcess()
        {
            var processes = Process.GetProcessesByName(ProcessName);
            return processes.Length > 0 ? processes[0] : null;
        }

        public int? GetProcessId()
        {
            var process = FindMonsterHunterProcess();
            return process?.Id;
        }
    }
}
