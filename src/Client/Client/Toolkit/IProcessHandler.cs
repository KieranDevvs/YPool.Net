namespace YPool.Client.Toolkit;

/// <summary><c>y.controls.ProcessHandler</c>: work queued with <see cref="Processor.AddProcess"/>.</summary>
public interface IProcessHandler
{
    void Process(int code, object? obj);
}
