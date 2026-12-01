using System.Globalization;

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
              --save <path>             Save after advancing (default mode, --phase3 or --phase4)
              --load <path>             Load before advancing (default mode, --phase3 or --phase4)
              --verify-determinism      Run the same configuration twice and compare fingerprints
              --verify-save-load        Compare uninterrupted execution with a save and resume
              --phase2                   Run Phase 2 scenario with population and basic needs
              --phase3                   Run Phase 3 scenario with companies, employment, and payroll
              --phase4                   Run Phase 4 scenario with production and household purchases
              --help, -h                Show this message
            """);
    }
}
