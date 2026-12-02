using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Population;

namespace CapitalismSim.Simulation.Core.Properties;

/// <summary>A residential unit with a person or company as owner and an optional resident household.</summary>
public enum PropertyUse { Residential, VacantLot, Commercial }

public sealed record ResidentialProperty(PropertyId Id, string Name, EntityId OwnerId, HouseholdId OccupantId)
{
    public PropertyUse Use { get; init; }
    public int Improvements { get; init; }
}

/// <summary>Tracks residential units and the current residence of each housed household.</summary>
public sealed class PropertiesState
{
    private readonly Dictionary<PropertyId, ResidentialProperty> _properties = new();
    private readonly Dictionary<HouseholdId, PropertyId> _residences = new();
    private readonly HashSet<PropertyId> _marketReservations = new();
    private readonly HashSet<PropertyId> _pledgedProperties = new();
    private readonly HashSet<PropertyId> _constructionReservations = new();
    private int _nonResidentialCount;

    public int Count => _properties.Count;
    public int ResidentialCount => Count - _nonResidentialCount;
    public int OccupiedCount => _residences.Count;

    public IEnumerable<ResidentialProperty> GetAllProperties() => _properties.Values;

    public ResidentialProperty? GetProperty(PropertyId id) => _properties.GetValueOrDefault(id);

    public PropertyId GetResidence(HouseholdId householdId) => _residences.GetValueOrDefault(householdId);
    public bool IsPledged(PropertyId propertyId) => _pledgedProperties.Contains(propertyId);

    public PropertyId Register(
        EntityIdAllocator allocator,
        string name,
        EntityId ownerId,
        PopulationState population,
        CompaniesState companies) => Register(allocator, name, ownerId, population, companies, PropertyUse.Residential);

    public PropertyId Register(
        EntityIdAllocator allocator, string name, EntityId ownerId, PopulationState population, CompaniesState companies, PropertyUse use)
    {
        ArgumentNullException.ThrowIfNull(allocator);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        RequireOwner(ownerId, population, companies);
        if (!Enum.IsDefined(use))
        {
            throw new ArgumentOutOfRangeException(nameof(use));
        }

        var propertyId = new PropertyId(allocator.Allocate());
        Restore(new ResidentialProperty(propertyId, name, ownerId, HouseholdId.None) { Use = use });
        return propertyId;
    }

    /// <summary>Changes title while preserving the identity and occupancy of the unit.</summary>
    public void AssignOwner(PropertyId propertyId, EntityId ownerId, PopulationState population, CompaniesState companies)
    {
        var property = RequireProperty(propertyId);
        RequireUnreserved(propertyId);
        RequireUnpledged(propertyId);
        RequireOwner(ownerId, population, companies);
        _properties[propertyId] = property with { OwnerId = ownerId };
    }

    /// <summary>Moves a household into a vacant unit and releases its previous unit, if any.</summary>
    public void MoveIn(HouseholdId householdId, PropertyId propertyId, PopulationState population)
    {
        var property = ValidateMoveIn(householdId, propertyId, population, fromMarket: false);
        if (property.OccupantId != householdId)
        {
            ApplyMoveIn(property, householdId);
        }
    }

    internal ResidentialProperty ValidateMoveIn(
        HouseholdId householdId, PropertyId propertyId, PopulationState population, bool fromMarket)
    {
        ArgumentNullException.ThrowIfNull(population);
        var property = RequireProperty(propertyId);
        if (property.Use != PropertyUse.Residential)
        {
            throw new InvalidOperationException("Somente imóveis residenciais podem receber moradores.");
        }

        if (!population.HouseholdExists(householdId))
        {
            throw new InvalidOperationException($"Household {householdId} does not exist.");
        }

        if (property.OccupantId == householdId)
        {
            return property;
        }

        if (!property.OccupantId.IsNone)
        {
            throw new InvalidOperationException($"Property {propertyId.EntityId.Value} is already occupied.");
        }

        var previous = GetResidence(householdId);
        RequireUnreserved(previous);
        if (!fromMarket)
        {
            RequireUnreserved(propertyId);
        }

        return property;
    }

    internal void ApplyMoveIn(ResidentialProperty property, HouseholdId householdId)
    {
        var previous = GetResidence(householdId);
        if (!previous.IsNone)
        {
            _properties[previous] = _properties[previous] with { OccupantId = HouseholdId.None };
        }

        _properties[property.Id] = property with { OccupantId = householdId };
        _residences[householdId] = property.Id;
    }

    public void Vacate(PropertyId propertyId)
    {
        var property = RequireProperty(propertyId);
        RequireUnreserved(propertyId);
        if (!property.OccupantId.IsNone)
        {
            _residences.Remove(property.OccupantId);
            _properties[propertyId] = property with { OccupantId = HouseholdId.None };
        }
    }

    internal void ReserveForMarket(PropertyId propertyId)
    {
        RequireOutsideConstruction(propertyId);
        if (!_marketReservations.Add(propertyId))
        {
            throw new InvalidOperationException($"Property {propertyId.EntityId.Value} is already reserved by the market.");
        }
    }

    internal void ReleaseMarketReservation(PropertyId propertyId) => _marketReservations.Remove(propertyId);

    internal void ReserveForConstruction(PropertyId id)
    {
        var property = RequireProperty(id);
        RequireUnreserved(id);
        RequireUnpledged(id);
        if (!property.OccupantId.IsNone)
        {
            throw new InvalidOperationException("A obra precisa de um imóvel desocupado.");
        }

        _constructionReservations.Add(id);
    }

    internal void CompleteConstruction(PropertyId id, PropertyUse use)
    {
        var property = RequireProperty(id);
        _properties[id] = property with { Use = use, Improvements = checked(property.Improvements + 1) };
        if (property.Use != PropertyUse.Residential && use == PropertyUse.Residential)
        {
            _nonResidentialCount--;
        }
        ReleaseConstruction(id);
    }

    internal void ReleaseConstruction(PropertyId id) => _constructionReservations.Remove(id);

    internal void CompleteSale(ResidentialProperty property, EntityId buyerId)
    {
        _properties[property.Id] = property with { OwnerId = buyerId };
        ReleaseMarketReservation(property.Id);
    }

    internal void RequireUnpledged(PropertyId id)
    {
        if (IsPledged(id))
        {
            throw new InvalidOperationException($"Property {id.EntityId.Value} secures an outstanding loan.");
        }
    }

    internal void Pledge(PropertyId propertyId) => _pledgedProperties.Add(propertyId);
    internal void ReleasePledge(PropertyId propertyId) => _pledgedProperties.Remove(propertyId);

    public IReadOnlyList<string> FindInvalidReferences(PopulationState population, CompaniesState companies)
    {
        var violations = new List<string>();
        foreach (var property in _properties.Values.OrderBy(property => property.Id.EntityId.Value))
        {
            if (!OwnerExists(property.OwnerId, population, companies))
            {
                violations.Add($"Property {property.Id.EntityId.Value} has no valid owner.");
            }

            if (!property.OccupantId.IsNone && !population.HouseholdExists(property.OccupantId))
            {
                violations.Add($"Property {property.Id.EntityId.Value} refers to a missing household.");
            }
        }

        return violations;
    }

    internal PropertiesState Clone()
    {
        var copy = new PropertiesState();
        foreach (var property in _properties.Values)
        {
            copy.Restore(property);
        }

        copy._marketReservations.UnionWith(_marketReservations);
        copy._pledgedProperties.UnionWith(_pledgedProperties);
        copy._constructionReservations.UnionWith(_constructionReservations);

        return copy;
    }

    internal void Restore(ResidentialProperty property)
    {
        _properties.Add(property.Id, property);
        if (property.Use != PropertyUse.Residential)
        {
            _nonResidentialCount++;
        }
        if (!property.OccupantId.IsNone)
        {
            _residences.Add(property.OccupantId, property.Id);
        }
    }

    private ResidentialProperty RequireProperty(PropertyId id) => GetProperty(id)
        ?? throw new InvalidOperationException($"Property {id.EntityId.Value} does not exist.");

    private void RequireUnreserved(PropertyId id)
    {
        RequireOutsideConstruction(id);
        if (_marketReservations.Contains(id))
        {
            throw new InvalidOperationException($"Property {id.EntityId.Value} is controlled by a listing or active lease.");
        }
    }

    private void RequireOutsideConstruction(PropertyId id)
    {
        if (_constructionReservations.Contains(id))
        {
            throw new InvalidOperationException("O imóvel está reservado para uma obra.");
        }
    }

    private static void RequireOwner(EntityId ownerId, PopulationState population, CompaniesState companies)
    {
        ArgumentNullException.ThrowIfNull(population);
        ArgumentNullException.ThrowIfNull(companies);
        if (!OwnerExists(ownerId, population, companies))
        {
            throw new InvalidOperationException($"Property owner {ownerId} must be an existing person or company.");
        }
    }

    private static bool OwnerExists(EntityId id, PopulationState population, CompaniesState companies) =>
        population.PersonExists(new PersonId(id)) || companies.CompanyExists(new CompanyId(id));
}
