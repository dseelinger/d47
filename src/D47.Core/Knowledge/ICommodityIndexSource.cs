namespace D47.Core.Knowledge;

/// <summary>The seam to the published commodity price index.</summary>
public interface ICommodityIndexSource
{
    /// <summary>
    /// The index, fetched first when the copy on disk is missing or stale. Null when no copy exists and none could be
    /// downloaded.
    /// </summary>
    Task<CommodityIndex?> GetAsync(CancellationToken cancellationToken);
}
