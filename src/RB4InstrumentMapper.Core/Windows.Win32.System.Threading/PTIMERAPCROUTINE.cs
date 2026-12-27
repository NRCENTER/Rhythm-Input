using System.CodeDom.Compiler;
using System.Runtime.InteropServices;

namespace Windows.Win32.System.Threading;

[UnmanagedFunctionPointer(CallingConvention.Winapi)]
[GeneratedCode("Microsoft.Windows.CsWin32", "0.3.183+73e6125f79.RR")]
internal unsafe delegate void PTIMERAPCROUTINE([Optional] void* lpArgToCompletionRoutine, uint dwTimerLowValue, uint dwTimerHighValue);
