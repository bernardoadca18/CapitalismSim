using System.Text.Json.Serialization;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Properties;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Persistence.Snapshots;

public sealed record RealEstateMarketSnapshotDto
{
    public required int SalesCount { get; init; }
    public required long SalesValueMinorUnits { get; init; }
    public required IReadOnlyList<PropertyListingSnapshotDto> Listings { get; init; }
    public required IReadOnlyList<RentalAgreementSnapshotDto> Leases { get; init; }
}

public sealed record PropertyListingSnapshotDto(
    [property: JsonRequired] long PropertyId,
    [property: JsonRequired] long PriceMinorUnits,
    [property: JsonRequired] int IntervalDays,
    [property: JsonRequired] int Periods);

public sealed record RentalAgreementSnapshotDto(
    [property: JsonRequired] long Id,
    [property: JsonRequired] long PropertyId,
    [property: JsonRequired] long LandlordId,
    [property: JsonRequired] long TenantHouseholdId,
    [property: JsonRequired] long RentMinorUnits,
    [property: JsonRequired] long StartDay,
    [property: JsonRequired] int IntervalDays,
    [property: JsonRequired] int Periods,
    [property: JsonRequired] long NextDueDay,
    [property: JsonRequired] long ArrearsMinorUnits,
    [property: JsonRequired] long PaidMinorUnits);

internal static class RealEstateSnapshot
{
    internal static RealEstateMarketSnapshotDto Capture(RealEstateMarketState market) => new()
    {
        SalesCount = market.SalesCount,
        SalesValueMinorUnits = market.SalesValueMinorUnits,
        Listings = market.GetListings().OrderBy(listing => listing.PropertyId.EntityId.Value)
            .Select(listing => new PropertyListingSnapshotDto(
                listing.PropertyId.EntityId.Value, listing.Price.MinorUnits, listing.RentIntervalDays, listing.RentPeriods))
            .ToArray(),
        Leases = market.GetLeases().OrderBy(lease => lease.Id.Value)
            .Select(lease => new RentalAgreementSnapshotDto(
                lease.Id.Value, lease.PropertyId.EntityId.Value, lease.LandlordId.Value, lease.HouseholdId.EntityId.Value,
                lease.Rent.MinorUnits, lease.StartDay, lease.IntervalDays, lease.Periods, lease.NextDueDay,
                lease.Arrears.MinorUnits, lease.Paid.MinorUnits))
            .ToArray(),
    };

    internal static RealEstateMarketState? Read(SimulationSnapshotDto snapshot, PropertiesState properties)
    {
        if (snapshot.RealEstateMarket is not { } data)
        {
            return null;
        }

        if (data.SalesCount < 0 || data.SalesValueMinorUnits < data.SalesCount
            || (data.SalesCount == 0 && data.SalesValueMinorUnits != 0)
            || data.Listings is null || data.Leases is null || snapshot.MoneyLedger is null)
        {
            throw new SnapshotFormatException("Invalid real estate market totals or missing market collections.");
        }

        var currency = new CurrencyCode(snapshot.MoneyLedger.Currency);
        var owners = new HashSet<long>();
        var tenants = new HashSet<long>();
        if (snapshot.Population is { } population)
        {
            owners.UnionWith(population.Individuals.Where(person => person.PersonalAccountId != 0).Select(person => person.PersonId));
            tenants.UnionWith(population.Households.Select(household => household.HouseholdId));
        }

        if (snapshot.Companies is { } companies)
        {
            owners.UnionWith(companies.Companies.Select(company => company.CompanyId));
        }

        var market = new RealEstateMarketState();
        market.RestoreSales(data.SalesCount, data.SalesValueMinorUnits);
        var reserved = new HashSet<PropertyId>();

        foreach (var entry in data.Listings)
        {
            if (entry is null || entry.PriceMinorUnits <= 0
                || ((entry.IntervalDays != 0 || entry.Periods != 0) && !ValidRent(entry.PriceMinorUnits, entry.IntervalDays, entry.Periods)))
            {
                throw new SnapshotFormatException("Invalid property listing terms.");
            }

            var property = GetProperty(properties, entry.PropertyId);
            if (!property.OccupantId.IsNone || !owners.Contains(property.OwnerId.Value) || !reserved.Add(property.Id)
                || (entry.Periods > 0 && property.Use != PropertyUse.Residential))
            {
                throw new SnapshotFormatException($"Property {entry.PropertyId} cannot have this listing.");
            }

            market.RestoreListing(new PropertyListing(property.Id, new Money(entry.PriceMinorUnits, currency), entry.IntervalDays, entry.Periods));
            properties.ReserveForMarket(property.Id);
        }

        long secondsPerDay = SimulationDuration.FromDays(1).TotalSeconds;
        long day = snapshot.Kernel.CurrentInstantSeconds / secondsPerDay;
        foreach (var entry in data.Leases)
        {
            var property = GetProperty(properties, entry.PropertyId);
            if (property.Use != PropertyUse.Residential || !tenants.Contains(entry.TenantHouseholdId) || !owners.Contains(entry.LandlordId)
                || !ValidRent(entry.RentMinorUnits, entry.IntervalDays, entry.Periods)
                || entry.StartDay < 0 || entry.StartDay > day
                || (long)entry.IntervalDays * entry.Periods > long.MaxValue / secondsPerDay - entry.StartDay)
            {
                throw new SnapshotFormatException($"Lease {entry.Id} has invalid references, rent, or term.");
            }

            long periodsCharged = Math.Min(entry.Periods, (day - entry.StartDay) / entry.IntervalDays);
            long charged = entry.RentMinorUnits * periodsCharged;
            long nextDueDay = periodsCharged == entry.Periods ? 0 : entry.StartDay + (periodsCharged + 1) * entry.IntervalDays;
            if (entry.NextDueDay != nextDueDay || entry.PaidMinorUnits < 0 || entry.PaidMinorUnits > charged
                || entry.ArrearsMinorUnits != charged - entry.PaidMinorUnits)
            {
                throw new SnapshotFormatException($"Lease {entry.Id} has inconsistent payment or due date records.");
            }

            if (nextDueDay != 0)
            {
                if (property.OwnerId.Value != entry.LandlordId || property.OccupantId.EntityId.Value != entry.TenantHouseholdId
                    || !reserved.Add(property.Id))
                {
                    throw new SnapshotFormatException($"Active lease {entry.Id} does not match the property's title and occupancy.");
                }

                properties.ReserveForMarket(property.Id);
            }

            market.RestoreLease(new RentalAgreement(
                new EntityId(entry.Id), property.Id, new EntityId(entry.LandlordId), new HouseholdId(new EntityId(entry.TenantHouseholdId)),
                new Money(entry.RentMinorUnits, currency), entry.StartDay, entry.IntervalDays, entry.Periods, nextDueDay,
                new Money(entry.ArrearsMinorUnits, currency), new Money(entry.PaidMinorUnits, currency)));
        }

        return market;
    }

    private static bool ValidRent(long rent, int interval, int periods) =>
        rent > 0 && interval > 0 && periods > 0 && rent <= long.MaxValue / periods;

    private static ResidentialProperty GetProperty(PropertiesState properties, long id) =>
        id > 0 && properties.GetProperty(new PropertyId(new EntityId(id))) is { } property
            ? property
            : throw new SnapshotFormatException($"Real estate state refers to a missing property {id}.");
}
