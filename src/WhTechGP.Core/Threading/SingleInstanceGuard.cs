using System;
using System.Threading;

namespace WhTechGP.Core.Threading;

/// <summary>
/// 单机单实例闸门：同一台电脑（含所有用户会话）同时只允许一个 WhTechGP 进程运行。
/// <para>
/// 用内核命名 Mutex 而不是「锁文件」的原因：进程被强杀 / 崩溃时，操作系统会自动释放句柄，
/// 不会留下需要人工清理的“假占用”；锁文件在这种情况下会残留，导致下次永远启动不了。
/// </para>
/// <para>
/// 名称固定在产品级常量里，因此把 EXE 复制到不同目录、用不同文件名启动，仍然算同一个实例。
/// </para>
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    // Global\ 是「整台电脑」作用域；非管理员会话不一定能创建全局内核对象，
    // 此时退化为 Local\（当前会话唯一），并向外暴露 Scope 供日志核查。
    private const string GlobalMutexName = @"Global\WhTechGP.Presentation.SingleInstance.v1";
    private const string LocalMutexName = @"Local\WhTechGP.Presentation.SingleInstance.v1";

    private Mutex? _mutex;
    private bool _ownsMutex;

    /// <summary>是否成功拿到运行所有权。</summary>
    public bool Acquired => _ownsMutex;

    /// <summary>实际生效的作用域：Global（整机）或 Local（当前会话）。</summary>
    public string Scope { get; private set; } = string.Empty;

    /// <summary>
    /// 尝试获取单实例所有权。第一个实例返回 <c>true</c>，后续实例返回 <c>false</c>。
    /// </summary>
    public bool TryAcquire()
    {
        if (_ownsMutex) return true;

        try
        {
            _mutex = new Mutex(true, GlobalMutexName, out bool createdNew);
            Scope = "Global";
            _ownsMutex = createdNew;
        }
        catch (UnauthorizedAccessException)
        {
            // 两种可能，必须分清：
            // 1) 当前账号没有创建 Global 内核对象的权限，且全局对象不存在 -> 退化为当前会话唯一；
            // 2) 全局对象已存在（别的会话/账号已经在跑），只是当前账号无权打开 -> 必须视为「已有实例」。
            // 若一律降级为 Local，多用户终端上就会绕过整机唯一约束。
            try
            {
                using var existing = Mutex.OpenExisting(GlobalMutexName);
                Scope = "Global";
                _ownsMutex = false;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                AcquireLocal();
            }
            catch (UnauthorizedAccessException)
            {
                Scope = "Global";
                _ownsMutex = false;
            }
        }
        catch (PlatformNotSupportedException)
        {
            AcquireLocal();
        }

        if (!_ownsMutex)
        {
            // 没拿到所有权时关闭本进程刚打开的句柄，避免自己占着内核对象不放。
            _mutex?.Close();
            _mutex = null;
        }

        return _ownsMutex;
    }

    private void AcquireLocal()
    {
        _mutex = new Mutex(true, LocalMutexName, out bool createdNew);
        Scope = "Local";
        _ownsMutex = createdNew;
    }

    public void Dispose()
    {
        if (_mutex is null) return;

        if (_ownsMutex)
        {
            try { _mutex.ReleaseMutex(); }
            catch (ApplicationException) { /* 已释放或不属于当前线程，退出阶段忽略 */ }
        }

        _mutex.Dispose();
        _mutex = null;
        _ownsMutex = false;
    }
}
