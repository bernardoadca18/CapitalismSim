using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Properties;
using Godot;

namespace CapitalismSim.Game;

public sealed partial class FirstShift
{
    private sealed record LotView(Node3D Root, Node3D Foundation, Node3D Frame, Node3D House, Node3D Shop, Label3D Sign);

    private LotView[] _lotViews = [];
    private Control _constructionShell = null!;
    private VBoxContainer _constructionFounding = null!;
    private VBoxContainer _constructionOperations = null!;
    private VBoxContainer _siteActions = null!;
    private Label _constructionTitle = null!;
    private Label _constructionNotice = null!;
    private Label _constructionCash = null!;
    private Label _constructionSupply = null!;
    private Label _lotStatus = null!;
    private Label _siteProgress = null!;
    private LineEdit _constructionName = null!;
    private OptionButton _lotChoice = null!;
    private OptionButton _constructionPlan = null!;
    private SpinBox _materialQuantity = null!;
    private Button _foundContractor = null!;
    private Button _buyLand = null!;
    private Button _buyMaterials = null!;
    private Button _investConstruction = null!;
    private Button _startWork = null!;
    private Button _sellBuilding = null!;
    private Button _rentBuilding = null!;
    private Button _crewAction = null!;
    private Button _advanceConstruction = null!;

    private bool ManagementOpen => _studioShell.Visible || _constructionShell.Visible || _marketShell.Visible;

    private static VBoxContainer CreateManagementPanel(Control screen, float width, out Control shell)
    {
        shell = new ColorRect { Color = new Color("#0e1b17ba"), Visible = false };
        screen.AddChild(shell);
        shell.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var center = new CenterContainer();
        shell.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) };
        var style = new StyleBoxFlat
        {
            BgColor = new Color("#172c25"),
            ContentMarginLeft = 24,
            ContentMarginRight = 24,
            ContentMarginTop = 20,
            ContentMarginBottom = 20,
        };
        style.SetCornerRadiusAll(9);
        panel.AddThemeStyleboxOverride("panel", style);
        center.AddChild(panel);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 8);
        panel.AddChild(body);
        return body;
    }

    private void BuildConstructionPanel(Control screen)
    {
        var body = CreateManagementPanel(screen, 620, out _constructionShell);
        _constructionTitle = MakeLabel("Obras", 28, Accent);
        _constructionCash = MakeLabel(string.Empty, 16, Ink);
        body.AddChild(_constructionTitle);
        body.AddChild(_constructionCash);
        _constructionFounding = new VBoxContainer();
        body.AddChild(_constructionFounding);
        _constructionName = new LineEdit { PlaceholderText = "Nome da construtora", MaxLength = Company.MaxNameLength };
        _constructionFounding.AddChild(_constructionName);
        _foundContractor = AddButton(_constructionFounding, "Abrir construtora", () => PerformConstruction(() =>
        {
            _session.FoundConstruction(_constructionName.Text);
            return "Construtora aberta. Escolha um terreno.";
        }));

        _constructionOperations = new VBoxContainer();
        _constructionOperations.AddThemeConstantOverride("separation", 8);
        body.AddChild(_constructionOperations);
        _constructionSupply = MakeLabel(string.Empty, 15, Ink);
        _constructionOperations.AddChild(_constructionSupply);
        var supplies = new HBoxContainer();
        _constructionOperations.AddChild(supplies);
        _materialQuantity = new SpinBox { MinValue = 1, MaxValue = ConstructionState.TotalMaterials, Value = 2, Suffix = "un." };
        supplies.AddChild(_materialQuantity);
        _buyMaterials = AddButton(supplies, "Comprar materiais", () => PerformConstruction(() =>
        {
            int quantity = (int)_materialQuantity.Value;
            _session.BuyMaterials(quantity);
            return $"{quantity} unidades entregues à construtora.";
        }));
        _investConstruction = AddButton(supplies, "Aportar", () => PerformConstruction(() =>
        {
            _session.InvestInConstruction();
            return "Aporte transferido ao caixa da construtora.";
        }));

        _lotChoice = new OptionButton();
        _lotChoice.AddItem("Lote A");
        _lotChoice.AddItem("Lote B");
        _lotChoice.Select(0);
        _lotChoice.ItemSelected += _ => RefreshConstructionPanel();
        _constructionOperations.AddChild(_lotChoice);
        _lotStatus = MakeLabel(string.Empty, 16, Ink);
        _constructionOperations.AddChild(_lotStatus);

        _buyLand = AddButton(_constructionOperations, "Comprar terreno", () => PerformConstruction(() =>
        {
            _session.BuyLot(SelectedLot().Id);
            return "Título do terreno transferido à construtora.";
        }));
        _constructionPlan = new OptionButton();
        _constructionPlan.AddItem("Casa", (int)ConstructionPlan.House);
        _constructionPlan.AddItem("Loja", (int)ConstructionPlan.Shop);
        _constructionPlan.Select(0);
        _constructionPlan.ItemSelected += _ => RefreshConstructionPanel();
        _constructionOperations.AddChild(_constructionPlan);
        _startWork = AddButton(_constructionOperations, "Abrir obra", () => PerformConstruction(() =>
        {
            var lot = SelectedLot();
            _session.OpenSite(lot.Id, SelectedPlan(lot));
            return "Obra aberta. Compre materiais e contrate a equipe.";
        }));

        _siteActions = new VBoxContainer();
        _constructionOperations.AddChild(_siteActions);
        _siteProgress = MakeLabel(string.Empty, 16, Accent);
        _siteProgress.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _siteActions.AddChild(_siteProgress);
        var crew = new HBoxContainer();
        _siteActions.AddChild(crew);
        _crewAction = AddButton(crew, "Contratar equipe", () => PerformConstruction(() =>
        {
            if (_session.ConstructionCrew)
            {
                _session.ReleaseBuilder();
                return "Equipe dispensada. O progresso foi preservado.";
            }

            _session.HireBuilder();
            return "Equipe contratada na folha da construtora.";
        }));
        AddButton(crew, "Cancelar obra", () => PerformConstruction(() =>
        {
            _session.CancelSite();
            return "Obra cancelada. Materiais já utilizados e despesas foram contabilizados.";
        }));

        var marketActions = new HBoxContainer();
        _constructionOperations.AddChild(marketActions);
        _sellBuilding = AddButton(marketActions, "Vender imóvel", () => PerformConstruction(() =>
        {
            var lot = SelectedLot();
            var price = _session.SellBuilding(lot.Id);
            return lot.Use == PropertyUse.Commercial
                ? $"Venda de {DisplayMoney(price)}. A loja virou depósito do fornecedor."
                : $"Venda de {DisplayMoney(price)} recebida pela construtora.";
        }));
        _rentBuilding = AddButton(marketActions, "Alugar à equipe", () => PerformConstruction(() =>
        {
            _session.RentBuilding(SelectedLot().Id);
            return "Contrato de aluguel assinado. A equipe se mudou para a casa.";
        }));
        _advanceConstruction = AddButton(_constructionOperations, "Avançar 1 dia", () => PerformConstruction(() =>
        {
            bool working = _session.Construction!.Site is not null;
            _session.Rest();
            return working && _session.Construction.Site is null ? "Obra entregue. Escolha o uso do imóvel." : "O dia avançou para toda a cidade.";
        }));

        _constructionNotice = MakeLabel(string.Empty, 15, new Color("#c2d8cc"));
        _constructionNotice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_constructionNotice);
        AddButton(body, "Voltar ao bairro", () => SetConstructionOpen(false));
    }

    private void SetConstructionOpen(bool open)
    {
        _constructionShell.Visible = open;
        _vehicleToggleRequested = false;
        Input.MouseMode = open ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        if (open)
        {
            RefreshConstructionPanel();
        }
    }

    private ResidentialProperty SelectedLot() => _session.GetLot(_lotChoice.Selected == 1);

    private ConstructionPlan SelectedPlan(ResidentialProperty property) => property.Use == PropertyUse.VacantLot
        ? (ConstructionPlan)_constructionPlan.GetSelectedId() : ConstructionPlan.Renovation;

    private void PerformConstruction(Func<string> action)
    {
        try
        {
            _constructionNotice.Text = action();
        }
        catch (Exception ex) when (IsWorldError(ex))
        {
            _constructionNotice.Text = ex.Message;
        }

        RefreshHud();
        RefreshConstructionPanel();
    }

    private void RefreshConstructionPanel()
    {
        if (!_session.IsOpen || _session.Construction is not { } construction)
        {
            return;
        }

        bool founded = !construction.CompanyId.IsNone;
        var currency = _session.Balance.Currency;
        _constructionTitle.Text = _session.ContractorName ?? "Abrir uma construtora";
        var cash = _session.ConstructionBalance;
        _constructionCash.Text = founded ? $"Dia {_session.Day}   ·   Caixa {DisplayMoney(cash)}   ·   Carteira {DisplayMoney(_session.Balance)}"
            : $"Carteira {DisplayMoney(_session.Balance)}   ·   Capital inicial {DisplayMoney(new Money(ConstructionState.InitialCapital, currency))}";
        _constructionFounding.Visible = !founded;
        _constructionOperations.Visible = founded;
        if (!founded)
        {
            return;
        }

        _constructionSupply.Text = $"Materiais próprios {construction.Materials}   ·   Fornecedor {construction.SupplierStock}   ·   Reserva {construction.SupplierReserve}"
            + (_session.SupplierDepot ? "   ·   Depósito ativo" : string.Empty);
        _buyMaterials.Text = $"Comprar · {DisplayMoney(new Money(ConstructionState.MaterialPrice, currency))}/un.";
        _investConstruction.Text = $"Aportar · {DisplayMoney(new Money(ConstructionState.AdditionalCapital, currency))}";
        var site = construction.Site;
        if (site is not null)
        {
            _lotChoice.Select(site.PropertyId == construction.FirstLotId ? 0 : 1);
        }

        _lotChoice.Disabled = site is not null;
        var lot = SelectedLot();
        bool owned = lot.OwnerId == construction.CompanyId.EntityId;
        bool isLand = lot.Use == PropertyUse.VacantLot;
        bool editable = owned && site is null && lot.OccupantId.IsNone;
        var listing = _session.GetListing(lot.Id);
        _lotStatus.Text = $"{LotUse(lot)} · {(owned ? "Da construtora" : "De terceiros")}";
        if (_session.GetActiveLease(lot.Id) is { } lease)
        {
            _lotStatus.Text += $" · Alugado até o dia {lease.EndDay} · Recebido {DisplayMoney(lease.Paid)}";
        }

        _buyLand.Visible = !owned && isLand && listing is not null && site is null;
        _buyLand.Text = listing is not null ? $"Comprar terreno · {DisplayMoney(listing.Price)}" : "Comprar terreno";
        _constructionPlan.Visible = editable && isLand;
        _startWork.Visible = editable;
        if (editable)
        {
            var terms = ConstructionState.TermsFor(SelectedPlan(lot));
            _startWork.Text = $"{(isLand ? "Abrir obra" : "Reformar")} · {terms.Days} d · {terms.Days * terms.MaterialsPerDay} un. · "
                + $"Folha {DisplayMoney(new Money(ConstructionState.DailyWage * terms.Days, currency))}";
        }

        _siteActions.Visible = site is not null;
        if (site is not null)
        {
            bool crew = _session.ConstructionCrew;
            var terms = ConstructionState.TermsFor(site.Plan);
            string state = !crew ? "Equipe pendente"
                : cash.MinorUnits < ConstructionState.DailyWage || cash.MinorUnits - ConstructionState.DailyWage < _session.ConstructionWageArrears
                    ? "Caixa insuficiente para quitar a folha"
                : construction.Materials < terms.MaterialsPerDay ? "Sem materiais · equipe segue na folha"
                : "Equipe e materiais disponíveis";
            _siteProgress.Text = $"{PlanName(site.Plan)} · {site.Progress}/{terms.Days} etapas · {state}";
            _crewAction.Text = crew ? "Dispensar equipe" : $"Contratar · {DisplayMoney(new Money(ConstructionState.DailyWage, currency))}/dia";
        }

        _sellBuilding.Visible = editable && !isLand;
        _sellBuilding.Text = $"Vender · {DisplayMoney(ConstructionState.SaleOffer(lot, currency))}";
        _rentBuilding.Visible = editable && lot.Use == PropertyUse.Residential;
        _rentBuilding.Text = $"Alugar · {DisplayMoney(new Money(ConstructionState.DailyRent, currency))}/dia";
    }

    private static string PlanName(ConstructionPlan plan) => plan switch
    {
        ConstructionPlan.House => "Casa",
        ConstructionPlan.Shop => "Loja",
        _ => "Reforma",
    };

    private static string LotUse(ResidentialProperty lot) => lot.Use switch
    {
        PropertyUse.Residential => $"Casa · Nível {lot.Improvements}",
        PropertyUse.Commercial => $"Loja · Nível {lot.Improvements}",
        _ => "Terreno vazio",
    };

    private void BuildConstructionLots() => _lotViews =
    [
        BuildLotView(new Vector3(-8.6f, 0, 5.9f)),
        BuildLotView(new Vector3(8.3f, 0, 5.9f)),
    ];

    private LotView BuildLotView(Vector3 location)
    {
        var root = new Node3D { Position = location, Visible = false };
        AddChild(root);
        Box(new Vector3(0, 0.02f, 0), new Vector3(4.6f, 0.08f, 4), "#aa996a", parent: root);
        var foundation = new Node3D();
        var frame = new Node3D();
        var house = new Node3D();
        var shop = new Node3D();
        root.AddChild(foundation);
        root.AddChild(frame);
        root.AddChild(house);
        root.AddChild(shop);
        Box(new Vector3(0, 0.14f, 0), new Vector3(3.85f, 0.22f, 3.35f), "#77766d", parent: foundation);
        foreach (float x in new[] { -1.62f, 1.62f })
        {
            foreach (float z in new[] { -1.27f, 1.27f })
            {
                Box(new Vector3(x, 1.26f, z), new Vector3(0.24f, 2.3f, 0.24f), "#8c6745", parent: frame);
            }
        }

        Box(new Vector3(0, 1.3f, 0), new Vector3(3.45f, 2.4f, 2.85f), "#b88965", parent: house);
        Box(new Vector3(0, 2.52f, 0), new Vector3(3.9f, 0.27f, 3.25f), "#6e4835", parent: house);
        Box(new Vector3(-0.67f, 1.08f, 1.43f), new Vector3(0.7f, 1.6f, 0.055f), "#523c34", parent: house);
        Box(new Vector3(0.68f, 1.44f, 1.43f), new Vector3(0.87f, 0.67f, 0.055f), "#aac2bc", parent: house);
        Box(new Vector3(0, 1.21f, 0), new Vector3(3.75f, 2.26f, 2.95f), "#719185", parent: shop);
        Box(new Vector3(0, 1.05f, 1.5f), new Vector3(2.15f, 1.65f, 0.07f), "#354e47", parent: shop);
        Box(new Vector3(0, 2.2f, 1.54f), new Vector3(4.0f, 0.23f, 0.67f), "#d4ad60", parent: shop);
        var label = new Label3D
        {
            Position = new Vector3(0, 2.9f, 0), FontSize = 40, OutlineSize = 6, PixelSize = 0.008f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Modulate = Ink,
        };
        root.AddChild(label);
        return new LotView(root, foundation, frame, house, shop, label);
    }

    private void RefreshConstructionLots()
    {
        var construction = _session.IsOpen ? _session.Construction : null;
        for (int index = 0; index < _lotViews.Length; index++)
        {
            var view = _lotViews[index];
            view.Root.Visible = construction is not null;
            if (construction is null)
            {
                continue;
            }

            var lot = _session.GetLot(index == 1);
            var site = construction.Site?.PropertyId == lot.Id ? construction.Site : null;
            view.Foundation.Visible = site is not null;
            view.Frame.Visible = site is { Progress: > 0 };
            view.House.Visible = lot.Use == PropertyUse.Residential;
            view.Shop.Visible = lot.Use == PropertyUse.Commercial;
            string status = site is not null ? PlanName(site.Plan) : lot.Use switch
            {
                PropertyUse.Commercial when lot.OwnerId == construction.SupplierId.EntityId => "Depósito",
                PropertyUse.Commercial => "Loja",
                PropertyUse.Residential => "Casa",
                _ => "Terreno",
            };
            view.Sign.Text = $"{lot.Name} · {status}";
        }
    }
}
