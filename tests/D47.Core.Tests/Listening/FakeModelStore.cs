using D47.Core.Listening;

namespace D47.Core.Tests.Listening;

/// <summary>A model store holding exactly the models it was named, and installing nothing.</summary>
public sealed class FakeModelStore(params string[] installed) : IModelStore
{
    public string Directory => "nowhere";

    public bool IsInstalled(SpeechModel model) => installed.Contains(model.Id);

    public string? PathOf(SpeechModel model) => IsInstalled(model) ? "nowhere" : null;

    public Task<ModelOffer?> DescribeAsync(SpeechModel model, CancellationToken cancellationToken = default) =>
        Task.FromResult<ModelOffer?>(null);

    public bool Remove(SpeechModel model) => false;

    public Task<ModelInstallResult> InstallAsync(
        SpeechModel model,
        IProgress<ModelProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ModelInstallResult(ModelInstall.Failed, "nothing is fetched in a test"));
}
