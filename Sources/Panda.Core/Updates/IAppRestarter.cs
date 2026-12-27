using System.Diagnostics;

namespace Panda.Core.Updates;

public interface IAppRestarter
{
    void CloseAndStart(ProcessStartInfo program);
}
