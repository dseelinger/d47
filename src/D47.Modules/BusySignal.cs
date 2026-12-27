namespace D47.Modules;

/// <summary>Whether d47 is busy, set from any thread without blocking and awaited by each running module's sender.</summary>
internal sealed class BusySignal
{
    private readonly Lock _gate = new();
    private bool _busy;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Set(bool busy)
    {
        lock (_gate)
        {
            if (_busy == busy)
            {
                return;
            }

            _busy = busy;
            _changed.SetResult();
            _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <summary>The state now, and a task that completes at the next change.</summary>
    public (bool Busy, Task Changed) Read()
    {
        lock (_gate)
        {
            return (_busy, _changed.Task);
        }
    }
}
