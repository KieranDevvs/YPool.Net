namespace YPool.Client.Toolkit;

/// <summary>Work queued with <see cref="Processor.AddProcess"/>.</summary>
public interface IProcessHandler
{
    void Process(int code, object? obj);
}
