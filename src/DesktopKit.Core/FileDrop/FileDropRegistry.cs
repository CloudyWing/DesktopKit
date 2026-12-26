namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// <see cref="IFileDropRegistry" /> 的記憶體實作。事件在鎖外引發。
/// </summary>
internal sealed class FileDropRegistry : IFileDropRegistry {
    private readonly Lock gate = new();
    private readonly List<Registration> registrations = [];

    public IReadOnlyList<IFileDropTarget> Targets {
        get {
            lock (gate) {
                return [.. registrations.Select(registration => registration.Target)];
            }
        }
    }

    public event EventHandler? TargetsChanged;

    public IDisposable Attach(IFileDropTarget target) {
        ArgumentNullException.ThrowIfNull(target);

        Registration registration = new(this, target);
        lock (gate) {
            registrations.Add(registration);
        }

        TargetsChanged?.Invoke(this, EventArgs.Empty);
        return registration;
    }

    public void DetachAll() {
        lock (gate) {
            if (registrations.Count == 0) {
                return;
            }

            registrations.Clear();
        }

        TargetsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Detach(Registration registration) {
        lock (gate) {
            if (!registrations.Remove(registration)) {
                return;
            }
        }

        TargetsChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Registration : IDisposable {
        private readonly FileDropRegistry owner;

        public Registration(FileDropRegistry owner, IFileDropTarget target) {
            this.owner = owner;
            Target = target;
        }

        public IFileDropTarget Target { get; }

        public void Dispose() {
            owner.Detach(this);
        }
    }
}
