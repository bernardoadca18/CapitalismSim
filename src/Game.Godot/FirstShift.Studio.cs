using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Economics;
using Godot;

namespace CapitalismSim.Game;

public sealed partial class FirstShift
{
    private Control _studioShell = null!;
    private Label _studioTitle = null!;
    private Label _studioBalance = null!;
    private Label _studioNotice = null!;
    private Label _studioEstimate = null!;
    private Label _studioStatus = null!;
    private Label _studioHistory = null!;
    private Label _studioHoldings = null!;
    private VBoxContainer _studioFounding = null!;
    private VBoxContainer _studioOperations = null!;
    private VBoxContainer _studioBrief = null!;
    private VBoxContainer _studioProgress = null!;
    private LineEdit _studioNameInput = null!;
    private LineEdit _projectTitleInput = null!;
    private OptionButton _formatChoice = null!;
    private CheckButton _licenseChoice = null!;
    private Button _studioAdvance = null!;
    private Button _studioRelease = null!;
    private Button _studioAcquire = null!;
    private Button _foundStudio = null!;
    private Button _startProject = null!;

    private void BuildStudioPanel(Control screen)
    {
        var body = CreateManagementPanel(screen, 546, out _studioShell);

        _studioTitle = MakeLabel("Estúdio", 28, Accent);
        body.AddChild(_studioTitle);
        _studioBalance = MakeLabel(string.Empty, 16, Ink);
        body.AddChild(_studioBalance);
        _studioFounding = new VBoxContainer();
        body.AddChild(_studioFounding);
        _studioNameInput = new LineEdit { PlaceholderText = "Nome do estúdio", MaxLength = Company.MaxNameLength };
        _studioFounding.AddChild(_studioNameInput);
        _foundStudio = AddButton(_studioFounding, "Abrir estúdio", () => PerformStudio(() =>
        {
            _session.FoundStudio(_studioNameInput.Text);
            return "Estúdio aberto. Escolha o primeiro projeto.";
        }));

        _studioOperations = new VBoxContainer();
        _studioOperations.AddThemeConstantOverride("separation", 10);
        body.AddChild(_studioOperations);
        _studioBrief = new VBoxContainer();
        _studioBrief.AddThemeConstantOverride("separation", 7);
        _studioOperations.AddChild(_studioBrief);
        _projectTitleInput = new LineEdit { PlaceholderText = "Título do projeto", MaxLength = MediaBusiness.MaxTitleLength };
        _studioBrief.AddChild(_projectTitleInput);
        var formatRow = new HBoxContainer();
        _studioBrief.AddChild(formatRow);
        _formatChoice = new OptionButton { CustomMinimumSize = new Vector2(145, 0) };
        _formatChoice.AddItem("Jogo", (int)MediaFormat.Game);
        _formatChoice.AddItem("Quadrinho", (int)MediaFormat.Comic);
        _formatChoice.Select(0);
        _formatChoice.ItemSelected += _ => RefreshStudio();
        formatRow.AddChild(_formatChoice);
        _licenseChoice = new CheckButton { Text = $"Adaptar {MediaBusiness.Franchise}" };
        _licenseChoice.Toggled += _ => RefreshStudio();
        formatRow.AddChild(_licenseChoice);
        _studioEstimate = MakeLabel(string.Empty, 15, Ink);
        _studioBrief.AddChild(_studioEstimate);
        _startProject = AddButton(_studioBrief, "Contratar e iniciar projeto", () => PerformStudio(() =>
        {
            _session.StartProject(_projectTitleInput.Text, SelectedMediaFormat(), _licenseChoice.ButtonPressed);
            _projectTitleInput.Clear();
            return "Equipe contratada pela folha do estúdio.";
        }));

        _studioProgress = new VBoxContainer();
        _studioOperations.AddChild(_studioProgress);
        _studioStatus = MakeLabel(string.Empty, 17, Ink);
        _studioStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _studioProgress.AddChild(_studioStatus);
        _studioAdvance = AddButton(_studioProgress, "Avançar 1 dia", () => PerformStudio(() =>
        {
            _session.Rest();
            return "O dia avançou para toda a cidade.";
        }));
        _studioRelease = AddButton(_studioProgress, "Lançar pela distribuidora", () => PerformStudio(() =>
        {
            var (gross, royalty) = _session.ReleaseProject();
            return $"Venda de {DisplayMoney(gross)} · Royalties {DisplayMoney(royalty)} · Líquido {DisplayMoney(gross - royalty)}";
        }));
        AddButton(_studioProgress, "Cancelar projeto", () => PerformStudio(() =>
        {
            _session.CancelProject();
            return "Projeto cancelado. Pagamentos já efetuados ficam no histórico.";
        }));

        _studioHistory = MakeLabel(string.Empty, 15, Ink);
        _studioHistory.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _studioOperations.AddChild(_studioHistory);
        _studioHoldings = MakeLabel(string.Empty, 15, Ink);
        _studioOperations.AddChild(_studioHoldings);
        _studioAcquire = AddButton(_studioOperations, "Comprar estúdio", () => PerformStudio(() =>
        {
            _session.AcquireStudio();
            return "Aquisição concluída. O acordo inclui os direitos de quadrinhos de Marés de Ferro.";
        }));
        AddButton(_studioOperations, "Aportar dinheiro pessoal", () => PerformStudio(() =>
        {
            _session.InvestInStudio();
            return "Aporte transferido ao caixa do estúdio.";
        }));

        _studioNotice = MakeLabel(string.Empty, 15, new Color("#c2d8cc"));
        _studioNotice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_studioNotice);
        AddButton(body, "Voltar ao bairro", () => SetStudioOpen(false));
    }

    private void SetStudioOpen(bool open)
    {
        _studioShell.Visible = open;
        _vehicleToggleRequested = false;
        Input.MouseMode = open ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        if (open)
        {
            RefreshStudio();
        }
    }

    private MediaFormat SelectedMediaFormat() => (MediaFormat)_formatChoice.GetSelectedId();

    private void PerformStudio(Func<string> action)
    {
        try
        {
            _studioNotice.Text = action();
        }
        catch (Exception ex) when (IsWorldError(ex))
        {
            _studioNotice.Text = ex.Message;
        }

        RefreshHud();
        RefreshStudio();
    }

    private void RefreshStudio()
    {
        if (!_session.IsOpen || _session.Media is not { } media)
        {
            return;
        }

        bool founded = !media.StudioId.IsNone;
        var currency = _session.Balance.Currency;
        _studioTitle.Text = _session.StudioName ?? "Abrir um estúdio";
        _studioBalance.Text = founded
            ? $"Caixa {DisplayMoney(_session.StudioBalance)}   ·   Carteira {DisplayMoney(_session.Balance)}\nAporte disponível de {DisplayMoney(new Money(MediaBusiness.CapitalContribution, currency))}"
            : $"Carteira {DisplayMoney(_session.Balance)}   ·   Capital inicial {DisplayMoney(new Money(MediaBusiness.InitialCapital, currency))}";
        _studioFounding.Visible = !founded;
        _studioOperations.Visible = founded;
        if (!founded)
        {
            return;
        }

        var project = media.OpenProject;
        _studioBrief.Visible = project is null;
        _studioProgress.Visible = project is not null;
        _studioHoldings.Visible = media.AcquiredOnDay is not null || project is null;
        _studioHoldings.Text = media.AcquiredOnDay is not null
            ? $"Subsidiária {_session.AcquisitionTargetName} · Direitos de quadrinhos"
            : "A aquisição inclui os direitos de adaptação para quadrinhos.";
        _studioAcquire.Visible = media.AcquiredOnDay is null && project is null;
        _studioAcquire.Text = $"Comprar {_session.AcquisitionTargetName} · {DisplayMoney(new Money(MediaBusiness.AcquisitionPrice, currency))}";
        if (project is null)
        {
            var format = SelectedMediaFormat();
            var terms = MediaBusiness.TermsFor(format);
            bool adapt = _licenseChoice.ButtonPressed;
            long payroll = terms.DailyWage * terms.Days;
            string creator = format == MediaFormat.Game ? "Programador" : "Ilustradora";
            string license = !adapt ? string.Empty : media.OwnsAdaptationRights(format)
                ? "\nDireito de adaptação adquirido · Sem royalties"
                : $"\nLicença de {MediaBusiness.LicenseDays} dias · {DisplayMoney(new Money(terms.LicenseFee, currency))} · {MediaBusiness.RoyaltyPercent}% de royalties";
            _studioEstimate.Text = $"{creator} · {terms.Days} dias · Folha {DisplayMoney(new Money(payroll, currency))}\n"
                + $"Oferta de distribuição {DisplayMoney(new Money(terms.GrossOffer(adapt), currency))}{license}";
        }
        else
        {
            bool ready = project.Status == MediaProjectStatus.Ready;
            bool expired = project.LicenseExpiryDay is { } expiry && _session.Day >= expiry;
            int total = MediaBusiness.TermsFor(project.Format).Days;
            string progress = ready ? "Pronto para lançar" : $"Produção · {project.PaidDays} de {total} dias pagos";
            string license = project.LicenseExpiryDay is { } limit ? $"\n{(expired ? "Licença expirada" : $"Licença válida até o início do dia {limit}")}" : string.Empty;
            _studioStatus.Text = $"{project.Title}\n{progress}{license}";
            _studioAdvance.Visible = !ready && !expired;
            _studioRelease.Visible = ready && !expired;
        }

        var history = media.Projects.Where(entry => !entry.IsOpen).TakeLast(3).Reverse();
        _studioHistory.Text = string.Join("\n", history.Select(entry => $"{entry.Title} · {(entry.Status == MediaProjectStatus.Released ? "Lançado" : "Cancelado")}"));
        _studioHistory.Visible = _studioHistory.Text.Length > 0;
    }
}
