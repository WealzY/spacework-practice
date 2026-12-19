namespace SpaceWork.Core;

public record User(long Id, string Name, string Email, bool IsAdmin);
public record Rate(long Id, string Name, long HourlyPriceKopecks);
public record Space(long Id, string Name, string Kind, int Capacity, double MapX, double MapY,
    long RateId, string RateName, long HourlyPriceKopecks, bool IsFree);
public record Plan(long Id, string Name, int DurationDays, int DiscountPercent);
public record Membership(long Id, long UserId, string PlanName, DateOnly StartsOn, DateOnly EndsOn, int DiscountPercent);
public record Quote(int Minutes, long HourlyPriceKopecks, int DiscountPercent, long TotalKopecks);
public record Booking(long Id, long UserId, string ClientName, string SpaceName, DateTime Start,
    DateTime End, string Status, int DiscountPercent, long TotalKopecks, string? PassCode);
public record ImportResult(int Rates, int Spaces);

/// <summary>Ошибка, которую можно показать пользователю.</summary>
public sealed class PracticeException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
