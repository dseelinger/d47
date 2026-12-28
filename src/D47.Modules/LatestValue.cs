namespace D47.Modules;

/// <summary>A value set from any thread without blocking and awaited by the senders that tell modules about it.</summary>
internal sealed class LatestValue<T>(T initial)
    where T : struct, IEquatable<T>
{
    private readonly Lock _gate = new();
    private T _value = initial;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Set(T value)
    {
        lock (_gate)
        {
            if (_value.Equals(value))
            {
                return;
            }

            _value = value;
            _changed.SetResult();
            _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <summary>The value now, and a task that completes at the next change.</summary>
    public (T Value, Task Changed) Read()
    {
        lock (_gate)
        {
            return (_value, _changed.Task);
        }
    }
}
