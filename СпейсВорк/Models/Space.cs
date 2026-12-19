namespace SpaceWork.Models;

/// <summary>Место из каталога с действующим для него тарифом.</summary>
public sealed class Space
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public int Capacity { get; set; }
    public string RateName { get; set; } = "";
    public long HourlyPriceKopecks { get; set; }
}
