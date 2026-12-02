using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Finance;
using Godot;

namespace CapitalismSim.Game;

public sealed partial class FirstShift
{
    private sealed record MarketRow(SecurityKind Kind, Label Text, Button Buy, Button Sell);

    private Control _marketShell = null!;
    private Label _marketWallet = null!;
    private Label _marketPool = null!;
    private Label _marketProtection = null!;
    private Label _marketNotice = null!;
    private Button _buyProtection = null!;
    private Button _marketAdvance = null!;
    private readonly List<MarketRow> _marketRows = [];

    private void BuildMarketsPanel(Control screen)
    {
        var body = CreateManagementPanel(screen, 660, out _marketShell);
        body.AddChild(MakeLabel("Corretora Aurora", 28, Accent));
        _marketWallet = MakeLabel(string.Empty, 16, Ink);
        body.AddChild(_marketWallet);
        _marketPool = MakeLabel(string.Empty, 16, Ink);
        _marketPool.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_marketPool);

        foreach (var kind in Enum.GetValues<SecurityKind>())
        {
            var row = new HBoxContainer();
            body.AddChild(row);
            var text = MakeLabel(string.Empty, 15, Ink);
            text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(text);
            var buy = AddButton(row, "Comprar 1", () => ExecuteMarketOrder(kind, buy: true));
            var sell = AddButton(row, "Vender 1", () => ExecuteMarketOrder(kind, buy: false));
            buy.CustomMinimumSize = new Vector2(94, 36);
            sell.CustomMinimumSize = new Vector2(94, 36);
            _marketRows.Add(new MarketRow(kind, text, buy, sell));
        }

        _marketProtection = MakeLabel(string.Empty, 15, Ink);
        _marketProtection.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_marketProtection);
        _buyProtection = AddButton(body, "Contratar proteção (CDS)", () => PerformMarket(() =>
        {
            _session.ProtectJunior();
            return "Prêmio pago. A garantia ficou separada no banco até a liquidação.";
        }));
        _marketAdvance = AddButton(body, "Avançar 1 dia", () => PerformMarket(() =>
        {
            bool open = _session.Securities!.Settlement is null;
            _session.Rest();
            return open && _session.Securities.Settlement is not null ? "Títulos e proteção liquidados." : "O dia avançou para toda a cidade.";
        }));
        _marketNotice = MakeLabel(string.Empty, 15, Accent);
        _marketNotice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_marketNotice);
        AddButton(body, "Voltar ao bairro", () => SetMarketsOpen(false));
    }

    private void SetMarketsOpen(bool open)
    {
        _marketShell.Visible = open;
        _vehicleToggleRequested = false;
        Input.MouseMode = open ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        if (open)
        {
            RefreshMarkets();
        }
    }

    private void ExecuteMarketOrder(SecurityKind kind, bool buy) => PerformMarket(() =>
    {
        var quote = _session.Quote(kind);
        _session.Trade(kind, buy);
        return $"{(buy ? "Compra" : "Venda")} liquidada por {DisplayMoney(buy ? quote.Ask : quote.Bid)}.";
    });

    private void PerformMarket(Func<string> action)
    {
        try
        {
            _marketNotice.Text = action();
        }
        catch (Exception ex) when (IsWorldError(ex))
        {
            _marketNotice.Text = ex.Message;
        }

        RefreshHud();
        RefreshMarkets();
    }

    private void RefreshMarkets()
    {
        if (!_session.IsOpen || _session.Securities is not { } market)
        {
            return;
        }

        var currency = _session.Balance.Currency;
        _marketWallet.Text = $"Dia {_session.Day} · Carteira {DisplayMoney(_session.Balance)}";
        _marketPool.Text = market.Settlement is { } end
            ? $"Recebíveis no dia {market.MaturityDay} · Sênior {Cash(end.SeniorPaid, currency)} de {Cash(market.SeniorFace, currency)}"
                + $" · Júnior {Cash(end.JuniorPaid, currency)} de {Cash(market.JuniorFace, currency)}\nSua carteira recebeu {Cash(end.InvestorPaid, currency)} nos títulos."
            : $"Dois financiamentos · Vencimento no dia {market.MaturityDay}\nRecebido {Cash(_session.PoolReceipts, currency)} de {Cash(market.TotalFace, currency)}"
                + $" · Em atraso {Cash(_session.PoolArrears, currency)}";

        foreach (var row in _marketRows)
        {
            var quote = _session.Quote(row.Kind);
            int units = market.Units(row.Kind);
            bool tradable = row.Kind == SecurityKind.Share || market.Settlement is null;
            string label = row.Kind switch
            {
                SecurityKind.Share => $"Ação · {_session.EquityIssuer}",
                SecurityKind.Senior => "Título sênior · prioridade no pagamento",
                _ => "Título júnior · recebe após o sênior",
            };
            row.Text.Text = $"{label} · {units} na carteira\n"
                + (tradable ? $"Comprar {DisplayMoney(quote.Ask)}  |  Vender {DisplayMoney(quote.Bid)}" : "Liquidado no vencimento");
            row.Buy.Disabled = !tradable || units == SecuritiesMarket.UnitsPerIssue;
            row.Sell.Disabled = !tradable || units == 0;
        }

        _buyProtection.Disabled = market.HasProtection || market.Settlement is not null;
        _marketProtection.Text = market.Settlement is { } result
            ? $"CDS · Pagamento {Cash(result.ProtectionPaid, currency)}"
            : $"CDS júnior · Prêmio {Cash(SecuritiesMarket.ProtectionPremium, currency)}"
                + $" · Cobertura até {Cash(SecuritiesMarket.ProtectionLimit, currency)}"
                + (market.HasProtection ? " · Ativo" : string.Empty);
    }

    private static string Cash(long minorUnits, CurrencyCode currency) => DisplayMoney(new Money(minorUnits, currency));
}
