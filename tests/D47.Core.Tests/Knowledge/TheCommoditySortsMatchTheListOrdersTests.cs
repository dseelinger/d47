using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>The Commodities page sorts by the same fields, in the same first direction, as <c>list_commodities</c> orders by (#2971).</summary>
public class TheCommoditySortsMatchTheListOrdersTests
{
    [Fact]
    public void EveryOrderButCategoryIsAColumnSort()
    {
        var sorts = SearchSorts.For(GalaxySearchKind.Commodities).Select(field => field.Name);

        Assert.Equal(CommodityListing.Orders.Where(order => order != CommodityListing.DefaultOrder).Order(), sorts.Order());
    }

    [Fact]
    public void EachSortStartsInTheDirectionTheListDefaultsTo()
    {
        foreach (var field in SearchSorts.For(GalaxySearchKind.Commodities))
        {
            Assert.Equal(CommodityListing.DescendingByDefault(field.Name), field.FirstDescending);
        }
    }
}
