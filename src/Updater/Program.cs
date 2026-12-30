using Hub;
using System.Runtime.InteropServices;
using var gate = new Mutex(true, @"Local\JIT.HUB.Update", out var acquired);
if (!acquired) return 1;
var root = AppContext.BaseDirectory;
try { SelfUpdate.Run(root, args is ["--apply"]); return 0; }
catch (Exception e)
{
    new Store(Data.Base).Log("self-update", e);
    MessageBoxW(0, "JIT HUB 시작 또는 업데이트에 실패했습니다. 기존 버전 복구를 시도합니다.\nStartup or update failed. Check the previous version and the Hub logs.", "JIT HUB", 16);
    if (args is ["--apply"]) try { SelfUpdate.Run(root, false); } catch { }
    return 1;
}
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(nint window, string text, string title, int flags);
