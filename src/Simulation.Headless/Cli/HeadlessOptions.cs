using System.Globalization;
using CapitalismSim.Simulation.Headless.Scenarios;

namespace CapitalismSim.Simulation.Headless.Cli;

/// <summary>
/// Parsed command-line options for the headless runner. Hand-rolled rather
/// than pulling in a command-line parsing library, since the surface area
/// is small and stable (see project brief section 33).
/// </summary>
public sealed class HeadlessOptions
{
    public ulong Seed { get; init; } = 123456UL;

    public int DurationDays { get; init; } = 365;

    public string? SavePath { get; init; }

    public string? LoadPath { get; init; }

    public bool VerifyDeterminism { get; init; }

    public bool VerifySaveLoad { get; init; }

    public bool Phase2 { get; init; }

    public bool Phase3 { get; init; }
    public bool Phase4 { get; init; }
    public bool Phase5 { get; init; }
    public bool Phase6 { get; init; }
    public bool Phase7 { get; init; }
    public bool Phase8 { get; init; }
    public bool Phase10 { get; init; }
    public bool Phase12 { get; init; }
    public bool Phase13 { get; init; }
    public bool Phase14 { get; init; }
    public bool Phase15 { get; init; }
    public StressProfile StressProfile { get; init; }

    public static HeadlessOptions Parse(string[] args)
    {
        ulong seed = 123456UL;
        int durationDays = 365;
        string? savePath = null;
        string? loadPath = null;
        bool verifyDeterminism = false;
        bool verifySaveLoad = false;
        bool phase2 = false;
        bool phase3 = false;
        bool phase4 = false;
        bool phase5 = false;
        bool phase6 = false;
        bool phase7 = false;
        bool phase8 = false;
        bool phase10 = false;
        bool phase12 = false;
        bool phase13 = false;
        bool phase14 = false;
        bool phase15 = false;
        StressProfile? stressProfile = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--seed":
                    seed = ulong.Parse(RequireValue(args, ref i, "--seed"), CultureInfo.InvariantCulture);
                    break;
                case "--duration-days":
                    durationDays = int.Parse(RequireValue(args, ref i, "--duration-days"), CultureInfo.InvariantCulture);
                    break;
                case "--save":
                    savePath = RequireValue(args, ref i, "--save");
                    break;
                case "--load":
                    loadPath = RequireValue(args, ref i, "--load");
                    break;
                case "--verify-determinism":
                    verifyDeterminism = true;
                    break;
                case "--verify-save-load":
                    verifySaveLoad = true;
                    break;
                case "--phase2":
                    phase2 = true;
                    break;

                case "--phase3":
                    phase3 = true;
                    break;

                case "--phase4":
                    phase4 = true;
                    break;

                case "--phase5":
                    phase5 = true;
                    break;
                case "--phase6":
                    phase6 = true;
                    break;
                case "--phase7":
                    phase7 = true;
                    break;
                case "--phase8":
                    phase8 = true;
                    break;
                case "--phase10":
                    phase10 = true;
                    break;
                case "--phase12":
                    phase12 = true;
                    break;
                case "--phase13":
                    phase13 = true;
                    break;
                case "--phase14":
                    phase14 = true;
                    break;
                case "--phase15":
                    phase15 = true;
                    break;
                case "--profile":
                    stressProfile = RequireValue(args, ref i, "--profile") switch
                    {
                        "local" => StressProfile.Local,
                        "regional" => StressProfile.Regional,
                        "population" => StressProfile.Population,
                        "churn" => StressProfile.Churn,
                        _ => throw new ArgumentException("--profile must be local, regional, population, or churn."),
                    };
                    break;
                case "--help":
                case "-h":
                    PrintUsage();
                    Environment.Exit(0);
                    break;
                default:
                    throw new ArgumentException($"Unrecognized argument: '{args[i]}'. Use --help for usage.");
            }
        }

        if (durationDays < 0)
        {
            throw new ArgumentException("--duration-days must not be negative.");
        }

        if (phase4 && (phase2 || phase3))
        {
            throw new ArgumentException("--phase4 cannot be combined with another scenario.");
        }

        if (phase5 && (phase2 || phase3 || phase4))
        {
            throw new ArgumentException("--phase5 cannot be combined with another scenario.");
        }

        if (phase6 && (phase2 || phase3 || phase4 || phase5))
        {
            throw new ArgumentException("--phase6 cannot be combined with another scenario.");
        }

        if (phase7 && (phase2 || phase3 || phase4 || phase5 || phase6))
        {
            throw new ArgumentException("--phase7 cannot be combined with another scenario.");
        }

        if (phase8 && (phase2 || phase3 || phase4 || phase5 || phase6 || phase7))
        {
            throw new ArgumentException("--phase8 cannot be combined with another scenario.");
        }

        if (phase10 && (phase2 || phase3 || phase4 || phase5 || phase6 || phase7 || phase8))
        {
            throw new ArgumentException("--phase10 cannot be combined with another scenario.");
        }

        if (phase12 && (phase2 || phase3 || phase4 || phase5 || phase6 || phase7 || phase8 || phase10))
        {
            throw new ArgumentException("--phase12 cannot be combined with another scenario.");
        }

        if (phase13 && (phase2 || phase3 || phase4 || phase5 || phase6 || phase7 || phase8 || phase10 || phase12))
        {
            throw new ArgumentException("--phase13 cannot be combined with another scenario.");
        }

        if (phase14 && (phase2 || phase3 || phase4 || phase5 || phase6 || phase7 || phase8 || phase10 || phase12 || phase13))
        {
            throw new ArgumentException("--phase14 cannot be combined with another scenario.");
        }

        if (phase15 && (phase2 || phase3 || phase4 || phase5 || phase6 || phase7 || phase8 || phase10 || phase12 || phase13 || phase14))
        {
            throw new ArgumentException("--phase15 cannot be combined with another scenario.");
        }

        if (stressProfile.HasValue && !phase8)
        {
            throw new ArgumentException("--profile requires --phase8.");
        }

        if (stressProfile.HasValue && loadPath is not null)
        {
            throw new ArgumentException("A Phase 8 snapshot already holds the population and topology. Omit --profile when resuming.");
        }

        if (phase8 && verifyDeterminism && verifySaveLoad)
        {
            throw new ArgumentException("Select one Phase 8 verification mode per run.");
        }

        if (phase8 && (verifyDeterminism || verifySaveLoad) && (savePath is not null || loadPath is not null))
        {
            throw new ArgumentException("Phase 8 verification creates its own runs. Use --save and --load with a regular run.");
        }

        return new HeadlessOptions
        {
            Seed = seed,
            DurationDays = durationDays,
            SavePath = savePath,
            LoadPath = loadPath,
            VerifyDeterminism = verifyDeterminism,
            VerifySaveLoad = verifySaveLoad,
            Phase2 = phase2,
            Phase3 = phase3,
            Phase4 = phase4,
            Phase5 = phase5,
            Phase6 = phase6,
            Phase7 = phase7,
            Phase8 = phase8,
            Phase10 = phase10,
            Phase12 = phase12,
            Phase13 = phase13,
            Phase14 = phase14,
            Phase15 = phase15,
            StressProfile = stressProfile ?? StressProfile.Local,
        };
    }

    private static string RequireValue(string[] args, ref int index, string flag)
    {
        if (index + 1 >= args.Length)
        {
            throw new ArgumentException($"Flag '{flag}' requires a value.");
        }

        index++;
        return args[index];
    }

    public static void PrintUsage()
    {
        Console.WriteLine("""
            CapitalismSim Simulation Headless

            Usage:
              dotnet run --project src/Simulation.Headless -- [options]

            Options:
              --seed <ulong>            World seed (default: 123456)
              --duration-days <int>     Days of simulated time to advance (default: 365)
              --save <path>             Save after advancing (default mode or phases 3–8)
              --load <path>             Load before advancing (default mode or phases 3–8)
              --verify-determinism      Run the same configuration twice and compare fingerprints
              --verify-save-load        Compare uninterrupted execution with a save and resume
              --phase2                   Run Phase 2 scenario with population and basic needs
              --phase3                   Run Phase 3 scenario with companies, employment, and payroll
              --phase4                   Run Phase 4 scenario with production and household purchases
              --phase5                   Run Phase 5 scenario with property title and occupancy
              --phase6                   Run Phase 6 scenario with real estate sales and rent
              --phase7                   Run Phase 7 scenario with savings, credit, and mortgages
              --phase8                   Run the integrated headless stress scenario
              --phase10                  Create or resume the first-shift world
              --phase12                  Create or resume the warehouse and courier world
              --phase13                  Create or resume the player studio world
              --phase14                  Create or resume the construction world
              --phase15                  Create or resume the securities world
              --profile <name>           Phase 8 workload: local, regional, population, or churn
              --help, -h                Show this message
            """);
    }
}
