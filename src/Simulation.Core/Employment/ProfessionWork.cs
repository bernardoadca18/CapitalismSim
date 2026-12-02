using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.State;

namespace CapitalismSim.Simulation.Core.Employment;

public enum Profession { Warehouse, Courier }

public enum WorkStage { CarryingInputs = 1, CarryingGoods = 2, ReadyForPayroll = 3 }

public sealed record WorkProgress(EmploymentContractId ContractId, WorkStage Stage, int CargoUnits);

/// <summary>Tracks the tasks required by the two playable shifts in the local goods economy.</summary>
public sealed class ProfessionWork(PersonId workerId, JobPositionId warehouseId, JobPositionId courierId)
{
    public const int BatchSize = 3;
    private WorkProgress? _progress;

    public PersonId WorkerId { get; } = workerId;
    public JobPositionId WarehouseId { get; } = warehouseId;
    public JobPositionId CourierId { get; } = courierId;

    public Profession? GetProfession(JobPositionId positionId) => positionId == WarehouseId ? Profession.Warehouse
        : positionId == CourierId ? Profession.Courier : null;

    public WorkProgress? GetProgress(EmploymentState employment) =>
        _progress is { } progress && employment.GetContract(progress.ContractId).IsActive ? progress : null;

    public bool IsPlayableShift(EmploymentContract contract) =>
        contract.PersonId == WorkerId && GetProfession(contract.JobPositionId) is not null;

    public void Collect(SimulationState state, EmploymentContractId contractId)
    {
        Profession profession = RequireActiveShift(state, contractId);
        if (GetProgress(state.Employment) is not null)
        {
            throw new InvalidOperationException("Já há uma tarefa em andamento neste turno.");
        }

        var market = state.BasicEconomy!;
        if (profession == Profession.Warehouse)
        {
            if (market.RemainingInputs == 0)
            {
                throw new InvalidOperationException("O armazém está sem insumos.");
            }

            _progress = new WorkProgress(contractId, WorkStage.CarryingInputs, 0);
        }
        else
        {
            int quantity = (int)Math.Min(market.UnitsAwaitingDelivery, BatchSize);
            if (quantity == 0)
            {
                throw new InvalidOperationException("Ainda não há produtos para entregar.");
            }

            _progress = new WorkProgress(contractId, WorkStage.CarryingGoods, quantity);
        }
    }

    public int Finish(SimulationState state, EmploymentContractId contractId)
    {
        Profession profession = RequireActiveShift(state, contractId);
        var progress = GetProgress(state.Employment);
        WorkStage required = profession == Profession.Warehouse ? WorkStage.CarryingInputs : WorkStage.CarryingGoods;
        if (progress?.ContractId != contractId || progress.Stage != required)
        {
            throw new InvalidOperationException("Passe na expedição para retirar o lote antes de concluir o turno.");
        }

        var market = state.BasicEconomy!;
        int quantity = progress.CargoUnits;
        if (profession == Profession.Warehouse)
        {
            quantity = market.ProduceForDelivery(BatchSize);
            if (quantity == 0)
            {
                throw new InvalidOperationException("O armazém está sem insumos.");
            }
        }
        else
        {
            market.ReleaseDelivery(quantity);
        }

        _progress = new WorkProgress(contractId, WorkStage.ReadyForPayroll, 0);
        return quantity;
    }

    private Profession RequireActiveShift(SimulationState state, EmploymentContractId contractId)
    {
        var contract = state.Employment.GetContract(contractId);
        if (!ReferenceEquals(state.Professions, this) || state.BasicEconomy is null || !contract.IsActive || !IsPlayableShift(contract))
        {
            throw new InvalidOperationException("Aceite a vaga correspondente no mural antes de trabalhar.");
        }

        return GetProfession(contract.JobPositionId)!.Value;
    }

    internal ProfessionWork Clone() => new(WorkerId, WarehouseId, CourierId) { _progress = _progress };

    internal void Restore(WorkProgress? progress) => _progress = progress;
}
