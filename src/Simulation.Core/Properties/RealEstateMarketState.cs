using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.State;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Properties;

public sealed record PropertyListing(PropertyId PropertyId, Money Price, int RentIntervalDays, int RentPeriods)
{
    public bool IsRental => RentPeriods > 0;
}

/// <summary>A fixed-term lease. A zero next due day marks an expired lease whose arrears remain payable.</summary>
public sealed record RentalAgreement(
    EntityId Id, PropertyId PropertyId, EntityId LandlordId, HouseholdId HouseholdId,
    Money Rent, long StartDay, int IntervalDays, int Periods, long NextDueDay,
    Money Arrears, Money Paid)
{
    public bool IsActive => NextDueDay != 0;
    public long EndDay => StartDay + (long)IntervalDays * Periods;
}

/// <summary>Offers, property purchases, and rental obligations in the shared economy.</summary>
public sealed class RealEstateMarketState
{
    private readonly Dictionary<PropertyId, PropertyListing> _listings = new();
    private readonly Dictionary<EntityId, RentalAgreement> _leases = new();

    internal RealEstateMarketState()
    {
    }

    public int SalesCount { get; private set; }
    public long SalesValueMinorUnits { get; private set; }
    public IEnumerable<PropertyListing> GetListings() => _listings.Values;
    public IEnumerable<RentalAgreement> GetLeases() => _leases.Values;
    public RentalAgreement? GetLease(EntityId id) => _leases.GetValueOrDefault(id);

    /// <summary>Quotes a base price adjusted by vacant units and households seeking a residence.</summary>
    public Money Quote(SimulationState state, Money basePrice)
    {
        RequireActiveMarket(state);
        RequirePrice(basePrice, state.MoneyLedger);
        int vacant = state.Properties.ResidentialCount - state.Properties.OccupiedCount;
        int seekers = state.Population.HouseholdCount - state.Properties.OccupiedCount;
        long adjustment = (basePrice.MinorUnits / 10) * seekers.CompareTo(vacant);
        return new Money(checked(basePrice.MinorUnits + adjustment), basePrice.Currency);
    }

    public void ListForSale(SimulationState state, PropertyId propertyId, EntityId ownerId, Money price) =>
        List(state, ownerId, new PropertyListing(propertyId, price, 0, 0));

    public void ListForRent(
        SimulationState state, PropertyId propertyId, EntityId ownerId, Money rent, int intervalDays, int periods)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(intervalDays);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(periods);
        _ = rent * periods; // The total obligation must fit in the ledger's monetary unit.
        List(state, ownerId, new PropertyListing(propertyId, rent, intervalDays, periods));
    }

    private void List(SimulationState state, EntityId ownerId, PropertyListing listing)
    {
        var property = GetProperty(state, listing.PropertyId);
        if (property.OwnerId != ownerId || !property.OccupantId.IsNone)
        {
            throw new InvalidOperationException("Only the owner of a vacant unit can list it.");
        }

        if (listing.IsRental && property.Use != PropertyUse.Residential)
        {
            throw new InvalidOperationException("O aluguel residencial exige uma moradia pronta.");
        }

        RequirePrice(listing.Price, state.MoneyLedger);
        _ = SettlementAccounts.ForOwner(state, ownerId);
        if (!listing.IsRental)
        {
            state.Properties.RequireUnpledged(property.Id);
        }

        state.Properties.ReserveForMarket(property.Id);
        _listings.Add(property.Id, listing);
    }

    public void CancelListing(SimulationState state, PropertyId propertyId, EntityId ownerId)
    {
        if (GetProperty(state, propertyId).OwnerId != ownerId || !_listings.Remove(propertyId))
        {
            throw new InvalidOperationException("An existing listing can only be canceled by the owner.");
        }

        state.Properties.ReleaseMarketReservation(propertyId);
    }

    public void Buy(SimulationState state, PropertyId propertyId, EntityId buyerId) =>
        SettleSale(state, propertyId, buyerId, buyerId);

    internal Money GetAskingPrice(PropertyId propertyId)
    {
        if (!_listings.TryGetValue(propertyId, out var listing) || listing.IsRental)
        {
            throw new InvalidOperationException("The property is not listed for sale.");
        }

        return listing.Price;
    }

    internal void SettleSale(SimulationState state, PropertyId propertyId, EntityId buyerId, EntityId payerId)
    {
        var price = GetAskingPrice(propertyId);
        var property = GetProperty(state, propertyId);
        state.Properties.RequireUnpledged(propertyId);
        if (buyerId == property.OwnerId)
        {
            throw new InvalidOperationException("A buyer must differ from the current owner.");
        }

        _ = SettlementAccounts.ForOwner(state, buyerId);
        var payer = SettlementAccounts.ForOwner(state, payerId);
        var seller = SettlementAccounts.ForOwner(state, property.OwnerId);
        int sales = checked(SalesCount + 1);
        long value = checked(SalesValueMinorUnits + price.MinorUnits);

        state.MoneyLedger.Transfer(payer, seller, price);
        state.Properties.CompleteSale(property, buyerId);
        _listings.Remove(propertyId);
        SalesCount = sales;
        SalesValueMinorUnits = value;
    }

    public EntityId SignLease(SimulationEngine engine, PropertyId propertyId, HouseholdId tenantId)
    {
        if (!_listings.TryGetValue(propertyId, out var listing) || !listing.IsRental)
        {
            throw new InvalidOperationException("The property is not listed for rent.");
        }

        var state = engine.State;
        RequireActiveMarket(state);
        var property = state.Properties.ValidateMoveIn(tenantId, propertyId, state.Population, fromMarket: true);
        var tenant = state.Population.GetHousehold(tenantId)!;
        if (tenant.Members.Contains(new PersonId(property.OwnerId)))
        {
            throw new InvalidOperationException("A household cannot rent a home from one of its own members.");
        }

        _ = SettlementAccounts.ForOwner(state, property.OwnerId);
        SettlementAccounts.RequireOwner(state.MoneyLedger, tenant.AccountId, tenantId.EntityId);
        long secondsPerDay = SimulationDuration.FromDays(1).TotalSeconds;
        long startDay = engine.Clock.Current.TotalSeconds / secondsPerDay;
        long termDays = (long)listing.RentIntervalDays * listing.RentPeriods;
        if (termDays > (long.MaxValue / secondsPerDay) - startDay)
        {
            throw new InvalidOperationException("The lease term exceeds the simulation clock.");
        }

        var id = engine.EntityIds.Allocate();
        var zero = Money.Zero(listing.Price.Currency);
        var lease = new RentalAgreement(
            id, propertyId, property.OwnerId, tenantId, listing.Price, startDay, listing.RentIntervalDays,
            listing.RentPeriods, startDay + listing.RentIntervalDays, zero, zero);
        state.Properties.ApplyMoveIn(property, tenantId);
        _listings.Remove(propertyId); // The reservation now belongs to the active lease.
        _leases.Add(id, lease);
        return id;
    }

    internal void ProcessDay(SimulationState state, long day)
    {
        var ledger = state.MoneyLedger;
        foreach (var lease in _leases.Values.OrderBy(lease => lease.Id.Value))
        {
            bool dueToday = lease.IsActive && lease.NextDueDay == day;
            if (!dueToday && lease.Arrears.IsZero)
            {
                continue;
            }

            var owed = dueToday ? lease.Arrears + lease.Rent : lease.Arrears;
            var tenant = state.Population.GetHousehold(lease.HouseholdId)
                ?? throw new InvalidOperationException($"Lease {lease.Id.Value} has no tenant household.");
            var landlord = SettlementAccounts.ForOwner(state, lease.LandlordId);
            SettlementAccounts.RequireOwner(ledger, tenant.AccountId, tenant.Id.EntityId);
            HouseholdBudget.FundSharedAccount(tenant, state.Population, ledger, owed);
            var balance = ledger.GetBalance(tenant.AccountId);
            var payment = balance < owed ? balance : owed;
            if (!payment.IsZero)
            {
                ledger.Transfer(tenant.AccountId, landlord, payment);
            }

            long nextDue = lease.NextDueDay;
            if (dueToday)
            {
                nextDue = day == lease.EndDay ? 0 : day + lease.IntervalDays;
                if (nextDue == 0)
                {
                    state.Properties.ReleaseMarketReservation(lease.PropertyId);
                    state.Properties.Vacate(lease.PropertyId);
                }
            }

            _leases[lease.Id] = lease with { NextDueDay = nextDue, Arrears = owed - payment, Paid = lease.Paid + payment };
        }
    }

    internal RealEstateMarketState Clone()
    {
        var copy = new RealEstateMarketState { SalesCount = SalesCount, SalesValueMinorUnits = SalesValueMinorUnits };
        foreach (var listing in _listings.Values)
        {
            copy._listings.Add(listing.PropertyId, listing);
        }

        foreach (var lease in _leases.Values)
        {
            copy._leases.Add(lease.Id, lease);
        }

        return copy;
    }

    internal void RestoreListing(PropertyListing listing) => _listings.Add(listing.PropertyId, listing);
    internal void RestoreLease(RentalAgreement lease) => _leases.Add(lease.Id, lease);

    internal void RestoreSales(int count, long value)
    {
        SalesCount = count;
        SalesValueMinorUnits = value;
    }

    private ResidentialProperty GetProperty(SimulationState state, PropertyId id)
    {
        RequireActiveMarket(state);
        return state.Properties.GetProperty(id) ?? throw new InvalidOperationException($"Property {id.EntityId.Value} does not exist.");
    }

    private void RequireActiveMarket(SimulationState state)
    {
        if (!ReferenceEquals(state.RealEstateMarket, this))
        {
            throw new InvalidOperationException("The market must belong to the simulation state.");
        }
    }

    private static void RequirePrice(Money price, MoneyLedger ledger)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(price.MinorUnits);
        if (price.Currency != ledger.Currency)
        {
            throw new ArgumentException("The price must use the ledger currency.", nameof(price));
        }
    }

}
