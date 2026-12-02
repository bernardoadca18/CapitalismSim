using CapitalismSim.Simulation.Core.Entities;

namespace CapitalismSim.Simulation.Core.Economics;

/// <summary>
/// A single producer converts one unit of input into one essential good.
/// Produced units enter retail stock or wait for delivery by a courier.
/// </summary>
public sealed class BasicEconomyState
{
    private const long MinimumPrice = 1250;
    private const long MaximumPrice = 5000;
    private const long PriceStep = 250;

    public CompanyId SellerId { get; }
    public long InitialInputs { get; }
    public int DailyProductionLimit { get; }
    public long UnitsProduced { get; private set; }
    public long UnitsDemanded { get; private set; }
    public long UnitsSold { get; private set; }
    public Money Revenue { get; private set; }
    public Money UnitPrice { get; private set; }
    public long UnitsAwaitingDelivery { get; private set; }

    public long RemainingInputs => InitialInputs - UnitsProduced;
    public long AvailableStock => UnitsProduced - UnitsSold - UnitsAwaitingDelivery;
    public long UnmetDemand => UnitsDemanded - UnitsSold;

    internal BasicEconomyState(
        CompanyId sellerId,
        long initialInputs,
        int dailyProductionLimit,
        Money unitPrice,
        long unitsProduced,
        long unitsDemanded,
        long unitsSold,
        Money revenue)
    {
        if (sellerId.IsNone)
        {
            throw new ArgumentException("A seller is required.", nameof(sellerId));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(initialInputs);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dailyProductionLimit);
        if (unitPrice.MinorUnits is < MinimumPrice or > MaximumPrice)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice));
        }

        if (unitsProduced < 0 || unitsProduced > initialInputs
            || unitsSold < 0 || unitsSold > unitsProduced || unitsSold > unitsDemanded)
        {
            throw new ArgumentException("Production, sales, and demand totals are inconsistent.");
        }

        // Division keeps the revenue bounds check safe for large totals.
        long revenuePerUnit = unitsSold == 0 ? 0 : revenue.MinorUnits / unitsSold;
        if (revenue.Currency != unitPrice.Currency || revenue.MinorUnits < 0
            || (unitsSold == 0 && !revenue.IsZero)
            || (unitsSold > 0 && (revenuePerUnit < MinimumPrice
                || revenuePerUnit > MaximumPrice
                || (revenuePerUnit == MaximumPrice && revenue.MinorUnits % unitsSold != 0))))
        {
            throw new ArgumentException("Sales revenue is inconsistent.", nameof(revenue));
        }

        SellerId = sellerId;
        InitialInputs = initialInputs;
        DailyProductionLimit = dailyProductionLimit;
        UnitPrice = unitPrice;
        UnitsProduced = unitsProduced;
        UnitsDemanded = unitsDemanded;
        UnitsSold = unitsSold;
        Revenue = revenue;
    }

    internal void Produce()
    {
        UnitsProduced += Math.Min(RemainingInputs, DailyProductionLimit);
    }

    internal int ProduceForDelivery(int requested)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requested);
        int count = (int)Math.Min(RemainingInputs, requested);
        UnitsProduced += count;
        UnitsAwaitingDelivery += count;
        return count;
    }

    internal void ReleaseDelivery(int quantity)
    {
        if (quantity <= 0 || quantity > UnitsAwaitingDelivery)
        {
            throw new InvalidOperationException("A carga disponível mudou. Confira a expedição.");
        }

        UnitsAwaitingDelivery -= quantity;
    }

    internal void RestoreDeliveryStock(long quantity) => UnitsAwaitingDelivery = quantity;

    internal int Buy(int requested, AccountId buyer, AccountId treasury, MoneyLedger ledger)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(requested);
        long nextDemand = checked(UnitsDemanded + requested);
        long affordable = ledger.GetBalance(buyer).MinorUnits / UnitPrice.MinorUnits;
        int quantity = (int)Math.Min(requested, Math.Min(AvailableStock, affordable));
        if (quantity > 0)
        {
            Money cost = UnitPrice * quantity;
            Money nextRevenue = Revenue + cost;
            ledger.Transfer(buyer, treasury, cost);
            UnitsSold += quantity;
            Revenue = nextRevenue;
        }

        UnitsDemanded = nextDemand;
        return quantity;
    }

    internal void UpdatePrice(long openingStock, long dailyDemand)
    {
        long price = UnitPrice.MinorUnits;
        if (dailyDemand > openingStock)
        {
            price = Math.Min(price + PriceStep, MaximumPrice);
        }
        else if (openingStock > dailyDemand)
        {
            price = Math.Max(price - PriceStep, MinimumPrice);
        }

        UnitPrice = new Money(price, UnitPrice.Currency);
    }

    internal BasicEconomyState Clone() => (BasicEconomyState)MemberwiseClone();
}
