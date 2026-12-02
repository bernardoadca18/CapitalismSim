using System.Globalization;
using System.Text;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Time;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Godot;

namespace CapitalismSim.Game;

public sealed partial class SimulationScreen : Control
{
    private const string DemoPath = "res://Data/demo.json";
    private static readonly Color Background = new("#101819");
    private static readonly Color Foreground = new("#f3f1e9");
    private static readonly Color Secondary = new("#a8b8b5");
    private static readonly Color Accent = new("#e0bd78");
    private readonly SimulationSession _session = new();
    private EmploymentContractId[] _activeContracts = [];
    private Label _worldClock = null!;
    private Label _economy = null!;
    private Label _entities = null!;
    private Label _status = null!;
    private OptionButton _contracts = null!;
    private Button _advanceDay = null!;
    private Button _advanceMonth = null!;
    private Button _save = null!;
    private Button _terminate = null!;

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        if (args.Length > 0 && args[0] == "--roundtrip")
        {
            RunRoundTrip(args);
            return;
        }

        BuildScreen();
        Open(ProjectSettings.GlobalizePath(DemoPath));
    }

    private void BuildScreen()
    {
        var background = new ColorRect { Color = Background, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 32);
        margin.AddThemeConstantOverride("margin_right", 32);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 16);
        margin.AddChild(root);

        root.AddChild(CreateLabel("CapitalismSim", 34, Foreground));
        _worldClock = CreateLabel("Nenhum mundo aberto", 16, Accent);
        root.AddChild(_worldClock);

        var toolbar = new HFlowContainer();
        toolbar.AddThemeConstantOverride("h_separation", 8);
        root.AddChild(toolbar);
        var openDialog = CreateFileDialog(FileDialog.FileModeEnum.OpenFile);
        openDialog.FileSelected += Open;
        var saveDialog = CreateFileDialog(FileDialog.FileModeEnum.SaveFile);
        saveDialog.CurrentDir = ProjectSettings.GlobalizePath("user://");
        saveDialog.CurrentFile = "capitalismsim-godot.simsave.json";
        saveDialog.FileSelected += path => Perform(() => _session.SaveCopy(path), "Cópia salva.");
        AddButton(toolbar, "Abrir save…", () => openDialog.PopupCenteredRatio(0.7f));
        _advanceDay = AddButton(toolbar, "Avançar 1 dia", () => Advance(1));
        _advanceMonth = AddButton(toolbar, "Avançar 30 dias", () => Advance(30));
        _save = AddButton(toolbar, "Salvar cópia…", () => saveDialog.PopupCenteredRatio(0.7f));

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        root.AddChild(scroll);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(body);
        var economy = AddSection(body, "Economia");
        _economy = CreateLabel(string.Empty, 17, Foreground);
        economy.AddChild(_economy);
        var entities = AddSection(body, "Empresas e moradias");
        _entities = CreateLabel(string.Empty, 16, Foreground);
        entities.AddChild(_entities);
        var employment = AddSection(body, "Vínculos de emprego");
        var actions = new HFlowContainer();
        actions.AddThemeConstantOverride("h_separation", 8);
        employment.AddChild(actions);
        _contracts = new OptionButton { CustomMinimumSize = new Vector2(250, 36) };
        actions.AddChild(_contracts);
        _terminate = AddButton(actions, "Encerrar vínculo", TerminateSelectedContract);

        _status = CreateLabel(string.Empty, 14, Secondary);
        root.AddChild(_status);
    }

    private void Open(string path) => Perform(() => _session.Open(path), $"Aberto: {Path.GetFileName(path)}");

    private void Advance(int days) => Perform(
        () => _session.Advance(days), days == 1 ? "Um dia simulado." : $"{days} dias simulados.");

    private void TerminateSelectedContract()
    {
        int selected = _contracts.Selected;
        if (selected >= 0 && selected < _activeContracts.Length)
        {
            var id = _activeContracts[selected];
            Perform(() => _session.EndEmployment(id), $"Vínculo #{id.EntityId.Value} encerrado.");
        }
    }

    private void Perform(Action action, string status)
    {
        try
        {
            action();
            _status.Text = status;
            _status.Modulate = Colors.White;
        }
        catch (Exception ex) when (IsWorldError(ex))
        {
            _status.Text = ex.Message;
            _status.Modulate = new Color("#ffb3a0");
        }

        Refresh();
    }

    private void Refresh()
    {
        var engine = _session.Engine;
        _advanceDay.Disabled = engine is null;
        _advanceMonth.Disabled = engine is null;
        _save.Disabled = engine is null;
        _terminate.Disabled = true;
        if (engine is null)
        {
            return;
        }

        var state = engine.State;
        var ledger = state.MoneyLedger;
        long day = engine.Clock.Current.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds;
        _worldClock.Text = $"Dia {day}  •  Semente {engine.WorldSeed}  •  Assinatura {_session.Fingerprint()}";
        var summary = new StringBuilder();
        summary.AppendLine(CultureInfo.InvariantCulture, $"{state.Population.IndividualCount} moradores · {state.Population.HouseholdCount} domicílios · {state.Employment.ActiveContractCount} vínculos ativos");
        summary.AppendLine(CultureInfo.InvariantCulture, $"Saldo do mundo: {FormatMoney(ledger.GetTotalBalance().MinorUnits)} {ledger.Currency.Code} em unidades mínimas");
        if (state.BasicEconomy is { } market)
        {
            summary.AppendLine(CultureInfo.InvariantCulture, $"Mercadorias: {market.UnitsSold} vendidas · {market.AvailableStock} em estoque · {market.UnmetDemand} não atendidas");
        }

        if (state.RealEstateMarket is { } housing)
        {
            summary.AppendLine(CultureInfo.InvariantCulture, $"Imóveis ocupados: {state.Properties.OccupiedCount}/{state.Properties.Count} · Aluguéis ativos: {housing.GetLeases().Count(lease => lease.IsActive)}");
        }

        if (state.Banking is { } bank)
        {
            summary.AppendLine(CultureInfo.InvariantCulture, $"Crédito: {bank.GetLoans().Count(loan => !loan.RemainingBalance.IsZero)} contratos em aberto · Atrasos: {FormatMoney(bank.GetLoans().Sum(loan => loan.Arrears.MinorUnits))}");
        }

        _economy.Text = summary.ToString().TrimEnd().ReplaceLineEndings("\n");
        var entities = new StringBuilder();
        foreach (var id in state.Companies.GetAllCompanyIds().OrderBy(id => id.EntityId.Value).Take(8))
        {
            var company = state.Companies.GetCompany(id)!;
            entities.AppendLine(CultureInfo.InvariantCulture, $"Empresa #{id.EntityId.Value}  {company.Name}  ·  caixa {FormatMoney(ledger.GetBalance(company.TreasuryAccountId).MinorUnits)}");
        }

        foreach (var property in state.Properties.GetAllProperties().OrderBy(property => property.Id.EntityId.Value).Take(8))
        {
            string occupancy = property.OccupantId.IsNone ? "vago" : $"domicílio #{property.OccupantId.EntityId.Value}";
            entities.AppendLine(CultureInfo.InvariantCulture, $"Imóvel #{property.Id.EntityId.Value}  {property.Name}  ·  titular #{property.OwnerId.Value}  ·  {occupancy}");
        }

        _entities.Text = entities.Length == 0
            ? "Este mundo ainda não tem empresas ou imóveis."
            : entities.ToString().TrimEnd().ReplaceLineEndings("\n");
        _contracts.Clear();
        _activeContracts = state.Employment.GetAllContractIds()
            .Where(id => state.Employment.GetContract(id).IsActive)
            .OrderBy(id => id.EntityId.Value)
            .ToArray();
        foreach (var id in _activeContracts)
        {
            var contract = state.Employment.GetContract(id);
            _contracts.AddItem($"#{id.EntityId.Value} • Pessoa #{contract.PersonId.EntityId.Value} • Empresa #{contract.CompanyId.EntityId.Value}");
        }

        _contracts.Disabled = _activeContracts.Length == 0;
        _terminate.Disabled = _contracts.Disabled;
        if (!_contracts.Disabled)
        {
            _contracts.Select(0);
        }
    }

    private static string FormatMoney(long minorUnits) => minorUnits.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"));

    private FileDialog CreateFileDialog(FileDialog.FileModeEnum mode)
    {
        var dialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem,
            FileMode = mode,
            Title = mode == FileDialog.FileModeEnum.SaveFile ? "Salvar uma cópia da simulação" : "Abrir snapshot da simulação",
        };
        dialog.AddFilter("*.json", "Snapshots JSON");
        AddChild(dialog);
        return dialog;
    }

    private static Button AddButton(Container parent, string title, Action action)
    {
        var button = new Button { Text = title, CustomMinimumSize = new Vector2(0, 36) };
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }

    private static Label CreateLabel(string text, int size, Color color)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static VBoxContainer AddSection(VBoxContainer parent, string title)
    {
        var panel = new PanelContainer();
        var style = new StyleBoxFlat
        {
            BgColor = new Color("#192526"),
            BorderColor = new Color("#2c3c3b"),
            ContentMarginLeft = 18,
            ContentMarginRight = 18,
            ContentMarginTop = 14,
            ContentMarginBottom = 16,
        };
        style.SetCornerRadiusAll(8);
        style.SetBorderWidthAll(1);
        panel.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(panel);
        var section = new VBoxContainer();
        section.AddThemeConstantOverride("separation", 8);
        panel.AddChild(section);
        section.AddChild(CreateLabel(title, 19, Accent));
        return section;
    }

    private void RunRoundTrip(string[] args)
    {
        try
        {
            if (args.Length is < 4 or > 5)
            {
                throw new ArgumentException("Usage: --roundtrip <input> <output> <days> [contract-to-end]");
            }

            _session.Open(args[1]);
            _session.Advance(int.Parse(args[3], CultureInfo.InvariantCulture));
            if (args.Length == 5)
            {
                _session.EndEmployment(new EmploymentContractId(new EntityId(long.Parse(args[4], CultureInfo.InvariantCulture))));
            }

            _session.SaveCopy(args[2]);
            GD.Print($"Godot simulation fingerprint: {_session.Fingerprint()}");
            GetTree().Quit();
        }
        catch (Exception ex) when (IsWorldError(ex) || ex is FormatException)
        {
            GD.PushError(ex.Message);
            GetTree().Quit(1);
        }
    }

    private static bool IsWorldError(Exception exception) =>
        exception is SnapshotFormatException or IOException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException or OverflowException;
}
