using CapitalismSim.Simulation.Core.Diagnostics;
using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Systems;
using CapitalismSim.Simulation.Core.Time;
using CapitalismSim.Simulation.Persistence.Snapshots;

namespace CapitalismSim.Game;

internal sealed class SimulationSession
{
    private readonly JsonFileSimulationSnapshotStore _store = new();
    private string? _sourcePath;

    public SimulationEngine? Engine { get; private set; }

    public void Open(string path, Action<SimulationEngine>? validateWorld = null)
    {
        string fullPath = Path.GetFullPath(path);
        var snapshot = _store.Load(fullPath);
        if (snapshot.Population is null || snapshot.MoneyLedger is null)
        {
            throw new SnapshotFormatException("O arquivo precisa conter uma simulação econômica com população e contas.");
        }

        var engine = SimulationSnapshotReader.Restore(snapshot);
        EconomicRuntime.RegisterDailySystems(engine);
        EconomicRuntime.RegisterEmploymentCommands(engine);
        validateWorld?.Invoke(engine);
        Engine = engine;
        _sourcePath = fullPath;
    }

    public void Advance(int days)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        RequireEngine().AdvanceBy(SimulationDuration.FromDays(days));
    }

    public void EndEmployment(EmploymentContractId contractId)
    {
        var engine = RequireEngine();
        engine.Commands.Dispatch(new TerminateEmploymentCommand
        {
            ContractId = contractId,
            EndDayIndex = engine.Clock.Current.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds,
        });
    }

    public void SaveCopy(string path)
    {
        string fullPath = Path.GetFullPath(path);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(fullPath, _sourcePath, comparison))
        {
            throw new InvalidOperationException("Escolha outro arquivo para preservar o save aberto.");
        }

        _store.Save(fullPath, SimulationSnapshotWriter.Capture(RequireEngine()));
    }

    public string Fingerprint() => SimulationStateFingerprint.Compute(RequireEngine());

    private SimulationEngine RequireEngine() => Engine ?? throw new InvalidOperationException("Abra um save para começar.");
}
