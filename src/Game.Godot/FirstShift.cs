using System.Globalization;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Godot;

namespace CapitalismSim.Game;

public sealed partial class FirstShift : Node3D
{
	private const float InteractionRange = 2.2f;
	private const float WalkSpeed = 4.2f;
	private const float CarDoorRange = 1.15f;
	private const float CargoTransferRange = 3.7f;
	private static readonly Vector3 Spawn = new(0, 0.88f, 6.4f);
	private static readonly Vector3 CarSpawn = new(2.8f, 0, 3.0f);
	private const float CarHeading = 1.37f;
	private static readonly Vector3 Jobs = new(-1.5f, 0, 0.8f);
	private static readonly Vector3 Work = new(-5.7f, 0, -3.0f);
	private static readonly Vector3 Market = new(5.2f, 0, -3.0f);
	private static readonly Vector3 Home = new(0, 0, 8.7f);
	private static readonly Vector3 Pickup = new(-8.5f, 0, -2.45f);
	private static readonly Vector3 Delivery = new(8.65f, 0, -2.1f);
	private static readonly Color Ink = new("#f7f1dd");
	private static readonly Color Accent = new("#e9bc70");
	private readonly FirstShiftSession _session = new();
	private CharacterBody3D _player = null!;
	private Camera3D _camera = null!;
	private DistrictCar _car = null!;
	private Node3D _professionStations = null!;
	private bool _driving;
	private bool _vehicleToggleRequested;
	private Control _menu = null!;
	private Label _wallet = null!;
	private Label _supply = null!;
	private Label _objective = null!;
	private Label _prompt = null!;
	private Label _controls = null!;
	private Label _feedback = null!;
	private Button _saveButton = null!;
	private Button _cancelShiftButton = null!;
	private float _pitch;

	public override void _Ready()
	{
		string[] args = OS.GetCmdlineUserArgs();
		if (args.Length > 0 && args[0] == "--play-loop")
		{
			SetPhysicsProcess(false);
			SetProcessUnhandledInput(false);
			RunLoopTest(args);
			return;
		}

		BuildDistrict();
		BuildConstructionLots();
		BuildHud();
		string demo = args switch
		{
			["--drive-loop"] => "first-shift.json",
			["--work-loop", ..] => "professions.json",
			["--studio-loop", ..] => "studio.json",
			["--construction-loop", ..] => "construction.json",
			_ => "markets.json",
		};
		Open(ProjectSettings.GlobalizePath($"res://Data/{demo}"));
		if (args is ["--drive-loop"])
		{
			SetPhysicsProcess(false);
			SetProcessUnhandledInput(false);
			_ = RunDrivingTest();
			return;
		}

		if (args is ["--work-loop", string midShift, string completed])
		{
			SetPhysicsProcess(false);
			SetProcessUnhandledInput(false);
			_ = RunProfessionTest(midShift, completed);
			return;
		}

		if (args is ["--studio-loop", string workingStudio, string releasedStudio])
		{
			SetPhysicsProcess(false);
			SetProcessUnhandledInput(false);
			RunStudioTest(workingStudio, releasedStudio);
			return;
		}

		if (args is ["--construction-loop", string workingSite, string deliveredSite])
		{
			SetPhysicsProcess(false);
			SetProcessUnhandledInput(false);
			RunConstructionTest(workingSite, deliveredSite);
			return;
		}

		if (args is ["--securities-loop", string pending, string settled])
		{
			SetPhysicsProcess(false);
			SetProcessUnhandledInput(false);
			RunMarketsTest(pending, settled);
			return;
		}

		SetPaused(!DisplayServer.WindowIsFocused());
		GetWindow().FocusExited += () =>
		{
			if (!ManagementOpen)
			{
				SetPaused(true);
			}
		};
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey { Pressed: true, Echo: false } key)
		{
			if (key.PhysicalKeycode == Key.Escape)
			{
				if (_marketShell.Visible)
				{
					SetMarketsOpen(false);
				}
				else if (_constructionShell.Visible)
				{
					SetConstructionOpen(false);
				}
				else if (_studioShell.Visible)
				{
					SetStudioOpen(false);
				}
				else
				{
					SetPaused(!_menu.Visible);
				}

				GetViewport().SetInputAsHandled();
				return;
			}

			if (_menu.Visible || !_session.IsOpen)
			{
				return;
			}

			if (key.PhysicalKeycode == Key.B && !_driving && !_constructionShell.Visible && !_marketShell.Visible && _session.Media is not null)
			{
				SetStudioOpen(!_studioShell.Visible);
				GetViewport().SetInputAsHandled();
				return;
			}

			if (key.PhysicalKeycode == Key.C && !_driving && !_studioShell.Visible && !_marketShell.Visible && _session.Construction is not null)
			{
				SetConstructionOpen(!_constructionShell.Visible);
				GetViewport().SetInputAsHandled();
				return;
			}

			if (key.PhysicalKeycode == Key.M && !_driving && !_studioShell.Visible && !_constructionShell.Visible && _session.Securities is not null)
			{
				SetMarketsOpen(!_marketShell.Visible);
				GetViewport().SetInputAsHandled();
				return;
			}

			if (ManagementOpen)
			{
				return;
			}

			if (key.PhysicalKeycode == Key.F)
			{
				_vehicleToggleRequested = true;
				GetViewport().SetInputAsHandled();
			}
			else if (key.PhysicalKeycode == Key.E && !_driving)
			{
				Interact(NearestStop());
				GetViewport().SetInputAsHandled();
			}
			else if (key.PhysicalKeycode == Key.Q && !_driving && _session.HasProfessions && NearestStop() == Stop.Jobs)
			{
				ChooseShift(Profession.Courier);
				GetViewport().SetInputAsHandled();
			}
		}

		if (_menu.Visible || ManagementOpen || _driving)
		{
			return;
		}

		if (@event is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
		{
			_player.RotateY(-motion.Relative.X * 0.0025f);
			_pitch = Math.Clamp(_pitch - motion.Relative.Y * 0.0025f, -1.45f, 1.45f);
			_camera.Rotation = new Vector3(_pitch, 0, 0);
		}
		else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
		{
			Input.MouseMode = Input.MouseModeEnum.Captured;
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_menu.Visible || ManagementOpen || !_session.IsOpen || Input.MouseMode != Input.MouseModeEnum.Captured)
		{
			return;
		}

		if (_vehicleToggleRequested)
		{
			_vehicleToggleRequested = false;
			ToggleVehicle();
		}

		float x = (Input.IsPhysicalKeyPressed(Key.D) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.A) ? 1 : 0);
		float z = (Input.IsPhysicalKeyPressed(Key.S) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.W) ? 1 : 0);
		MoveControlledActor(x, z, Input.IsPhysicalKeyPressed(Key.Space), (float)delta);
		RefreshPrompt();
	}

	private void MoveControlledActor(float x, float z, bool brake, float delta)
	{
		if (_driving)
		{
			_car.Drive(-z, -x, brake, delta);
			return;
		}

		_player.Velocity = _player.Basis * new Vector3(x, 0, z).Normalized() * WalkSpeed;
		_player.MoveAndSlide();
	}

	private bool IsNearCarDoor() =>
		_player.GlobalPosition.DistanceTo(_car.DoorPosition(-1, Spawn.Y)) <= CarDoorRange ||
		_player.GlobalPosition.DistanceTo(_car.DoorPosition(1, Spawn.Y)) <= CarDoorRange;

	private void ToggleVehicle()
	{
		if (!_driving)
		{
			if (IsNearCarDoor())
			{
				if (IsCarPathClear(_player.GlobalPosition))
				{
					SetDriving(true);
					_feedback.Text = string.Empty;
				}
				else
				{
					_feedback.Text = "Aproxime-se por uma porta livre.";
				}
			}

			return;
		}

		if (!_car.CanStopToExit)
		{
			_feedback.Text = "Pare o carro antes de sair.";
			return;
		}

		foreach (int side in new[] { -1, 1 })
		{
			var position = _car.DoorPosition(side, Spawn.Y);
			var exitPose = new Transform3D(_car.GlobalBasis, position);
			if (_player.TestMove(exitPose, Vector3.Zero, safeMargin: 0.04f, recoveryAsCollision: true)
				|| !IsCarPathClear(position))
			{
				continue;
			}

			_player.GlobalTransform = exitPose;
			_camera.Rotation = Vector3.Zero;
			_pitch = 0;
			SetDriving(false);
			_feedback.Text = string.Empty;
			return;
		}

		_feedback.Text = "Sem espaço nas portas. Mude a posição do carro.";
	}

	private bool IsCarPathClear(Vector3 outside)
	{
		var crossing = PhysicsRayQueryParameters3D.Create(_car.GlobalPosition + Vector3.Up * Spawn.Y, outside,
			_player.CollisionMask, [_car.GetRid(), _player.GetRid()]);
		crossing.HitFromInside = true;
		return GetWorld3D().DirectSpaceState.IntersectRay(crossing).Count == 0;
	}

	private void SetDriving(bool driving)
	{
		_driving = driving;
		_car.Stop();
		_player.CollisionLayer = driving ? 0u : 1u;
		_player.Velocity = Vector3.Zero;
		if (driving)
		{
			_car.DrivingCamera.MakeCurrent();
		}
		else
		{
			_camera.MakeCurrent();
		}

		_controls.Text = driving
			? "W/S  Acelerar e ré   ·   A/D  Virar   ·   Espaço  Frear   ·   Esc  Menu"
			: "WASD  Andar   ·   Mouse  Olhar   ·   E  Interagir   ·   F  Carro   ·   Esc  Menu"
				+ (_session.Media is not null ? "   ·   B  Estúdio" : string.Empty)
				+ (_session.Construction is not null ? "   ·   C  Obras" : string.Empty)
				+ (_session.Securities is not null ? "   ·   M  Corretora" : string.Empty);
	}

	private enum Stop { None, Jobs, Work, Market, Home, Pickup, Delivery }

	private static readonly (Stop Stop, Vector3 Position)[] Stops =
	[
		(Stop.Jobs, Jobs), (Stop.Work, Work), (Stop.Market, Market), (Stop.Home, Home),
		(Stop.Pickup, Pickup), (Stop.Delivery, Delivery),
	];

	private Stop NearestStop()
	{
		var position = _player.Position with { Y = 0 };
		bool hasProfessions = _session.HasProfessions;
		var nearest = Stop.None;
		float closestDistance = InteractionRange * InteractionRange;
		foreach (var (stop, location) in Stops)
		{
			if (!hasProfessions && stop is Stop.Pickup or Stop.Delivery)
			{
				continue;
			}

			float distance = position.DistanceSquaredTo(location);
			if (distance < closestDistance)
			{
				nearest = stop;
				closestDistance = distance;
			}
		}

		return nearest;
	}

	private void Interact(Stop stop)
	{
		switch (stop)
		{
			case Stop.Jobs:
				ChooseShift(Profession.Warehouse);
				break;
			case Stop.Work:
				CompleteWork(Profession.Warehouse);
				break;
			case Stop.Pickup:
				Perform(() =>
				{
					if (_session.ActiveProfession == Profession.Courier)
					{
						RequireCarAt(Pickup, "expedição");
					}

					_session.Collect();
					return _session.Cargo > 0 ? $"Carga de {_session.Cargo} unidades colocada no carro." : "Insumos retirados.";
				});
				break;
			case Stop.Delivery:
				CompleteWork(Profession.Courier);
				break;
			case Stop.Market:
				Perform(() => _session.BuyProvision()
					? "Provisão comprada. Ela atende a próxima refeição em casa."
					: (_session.Stock == 0 ? "O mercado está sem estoque." : "O saldo é insuficiente para esta compra."));
				break;
			case Stop.Home:
				Perform(() =>
				{
					long before = _session.Pantry.Consumed;
					_session.Rest();
					return _session.Pantry.Consumed > before ? "Você consumiu uma provisão em casa." : "Você descansou. A despensa estava vazia.";
				});
				break;
		}
	}

	private void ChooseShift(Profession profession) => Perform(() =>
	{
		_session.AcceptShift(profession);
		return profession == Profession.Courier ? "Vaga de entregador aceita." : "Vaga do armazém aceita.";
	});

	private void RequireCarAt(Vector3 stop, string destination)
	{
		if (_car.Position.DistanceTo(stop) > CargoTransferRange || !_car.CanStopToExit)
		{
			throw new InvalidOperationException($"Estacione o carro perto da {destination} antes de transferir a carga.");
		}
	}

	private void CompleteWork(Profession profession) => Perform(() =>
	{
		if (profession == Profession.Courier && _session.ActiveProfession == Profession.Courier)
		{
			RequireCarAt(Delivery, "recepção");
		}

		long provisionsBefore = _session.Pantry.Consumed;
		var (paid, promised, units) = _session.CompleteShift(profession);
		string pay = $"Turno concluído. Salário recebido: {DisplayMoney(paid)} de {DisplayMoney(promised)}.";
		string inventory = units == 0 ? string.Empty : profession == Profession.Warehouse
			? $"\n{units} unidades disponíveis na expedição." : $"\n{units} unidades entregues ao mercado.";
		return pay + inventory + (_session.Pantry.Consumed > provisionsBefore ? "\nVocê usou uma provisão." : string.Empty);
	});

	private void Open(string path) => Perform(() =>
	{
		_session.Open(path);
		_studioShell.Hide();
		_studioNotice.Text = string.Empty;
		_constructionShell.Hide();
		_constructionNotice.Text = string.Empty;
		_marketShell.Hide();
		_marketNotice.Text = string.Empty;
		_professionStations.Visible = _session.HasProfessions;
		_player.Position = Spawn;
		_player.Rotation = Vector3.Zero;
		_camera.Rotation = Vector3.Zero;
		_car.Position = CarSpawn;
		_car.Rotation = new Vector3(0, CarHeading, 0);
		_pitch = 0;
		_vehicleToggleRequested = false;
		SetDriving(false);
		return "Partida aberta.";
	});

	private void Perform(Func<string> action)
	{
		try
		{
			_feedback.Text = action();
		}
		catch (Exception ex) when (IsWorldError(ex))
		{
			_feedback.Text = ex.Message;
		}

		RefreshHud();
	}

	private void RefreshHud()
	{
		_saveButton.Disabled = !_session.IsOpen;
		_cancelShiftButton.Disabled = !_session.IsOpen || !_session.OnShift;
		if (!_session.IsOpen)
		{
			_objective.Text = "Carregue uma partida para começar.";
			return;
		}

		_wallet.Text = $"Dia {_session.Day}   •   Carteira {DisplayMoney(_session.Balance)}   •   Provisões {_session.Pantry.Available}";
		_supply.Visible = _session.HasProfessions;
		_supply.Text = $"Expedição {_session.WarehouseStock}   •   Carga no carro {_session.Cargo}   •   Mercado {_session.Stock}";
		_objective.Text = (_session.ActiveProfession, _session.Stage) switch
		{
			(Profession.Warehouse, _) when !_session.HasProfessions => "Vá ao armazém. Você pode ir a pé ou de carro.",
			(Profession.Warehouse, WorkStage.CarryingInputs or WorkStage.ReadyForPayroll) => "Leve os insumos à bancada do armazém.",
			(Profession.Warehouse, _) => "Retire os insumos na expedição, à esquerda do armazém.",
			(Profession.Courier, WorkStage.CarryingGoods or WorkStage.ReadyForPayroll) => "Leve a carga à recepção, à direita do mercado.",
			(Profession.Courier, _) => "Estacione perto da expedição e carregue os produtos.",
			_ when _session.Pantry.Available > 0 => "Descanse em casa ou aceite outro turno no mural.",
			_ when _session.Balance >= _session.Price && _session.Stock > 0 => "Compre no mercado ou aceite outro turno no mural.",
			_ => "Escolha um turno no mural de empregos.",
		};
		RefreshPrompt();
		RefreshConstructionLots();
	}

	private void RefreshPrompt()
	{
		if (_driving)
		{
			int speed = Mathf.RoundToInt(Mathf.Abs(_car.Speed) * 3.6f);
			_prompt.Text = $"{speed} km/h   ·   {(_car.CanStopToExit ? "F  Sair do carro" : "Freie para sair")}";
			_prompt.Show();
			return;
		}

		var profession = _session.ActiveProfession;
		var stage = _session.Stage;
		string prompt = NearestStop() switch
		{
			Stop.Jobs => ShiftBoardPrompt(),
			Stop.Work when profession == Profession.Warehouse => !_session.HasProfessions || stage is not null
				? "E   Processar lote e concluir turno" : "Retire os insumos na expedição",
			Stop.Work => "Bancada do operador do armazém",
			Stop.Pickup when profession == Profession.Warehouse && stage is null => "E   Retirar insumos",
			Stop.Pickup when profession == Profession.Courier && stage is null => "E   Carregar o carro",
			Stop.Pickup => $"Expedição · {_session.WarehouseStock} unidades disponíveis",
			Stop.Delivery when profession == Profession.Courier && stage is not null => "E   Descarregar e concluir turno",
			Stop.Delivery => "Recepção de mercadorias",
			Stop.Market => _session.Stock > 0 ? $"E   Comprar provisão · {DisplayMoney(_session.Price)}" : "Mercado sem estoque",
			Stop.Home => "E   Descansar em casa",
			_ => string.Empty,
		};
		if (IsNearCarDoor())
		{
			prompt = prompt.Length == 0 ? "F   Entrar no carro" : $"{prompt}   ·   F  Entrar no carro";
		}

		_prompt.Text = prompt;
		_prompt.Visible = prompt.Length > 0;
	}

	private string ShiftBoardPrompt()
	{
		if (_session.OnShift)
		{
			return "Turno em andamento";
		}

		string warehouse = _session.RemainingInputs > 0 || !_session.HasProfessions
			? DisplayMoney(_session.GetWage(Profession.Warehouse)) : "sem insumos";
		if (!_session.HasProfessions)
		{
			return $"E   Aceitar turno · {warehouse}";
		}

		string courier = _session.WarehouseStock > 0 ? DisplayMoney(_session.GetWage(Profession.Courier)) : "sem carga";
		return $"E  Armazém · {warehouse}   |   Q  Entregador · {courier}";
	}

	private void SetPaused(bool paused)
	{
		_menu.Visible = paused;
		_vehicleToggleRequested = false;
		Input.MouseMode = paused ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
	}

	private void BuildHud()
	{
		var layer = new CanvasLayer();
		AddChild(layer);
		var screen = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		layer.AddChild(screen);
		screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		var status = AddOverlay(screen, Control.LayoutPreset.TopLeft, new Vector2(24, 24));
		status.AddChild(MakeLabel("Primeiro turno", 24, Accent));
		_wallet = MakeLabel(string.Empty, 17, Ink);
		status.AddChild(_wallet);
		_supply = MakeLabel(string.Empty, 15, Ink);
		status.AddChild(_supply);
		_objective = MakeLabel(string.Empty, 17, Ink);
		status.AddChild(_objective);
		_feedback = MakeLabel(string.Empty, 15, new Color("#c2d8cc"));
		status.AddChild(_feedback);

		var help = AddOverlay(screen, Control.LayoutPreset.BottomLeft, new Vector2(24, -111));
		_prompt = MakeLabel(string.Empty, 21, Accent);
		_prompt.Hide();
		help.AddChild(_prompt);
		_controls = MakeLabel(string.Empty, 15, Ink);
		help.AddChild(_controls);

		var pause = AddOverlay(screen, Control.LayoutPreset.TopRight, new Vector2(-260, 24));
		_menu = (Control)pause.GetParent();
		pause.AddChild(MakeLabel("Partida", 21, Accent));
		var open = CreateDialog(FileDialog.FileModeEnum.OpenFile);
		open.FileSelected += Open;
		var save = CreateDialog(FileDialog.FileModeEnum.SaveFile);
		save.CurrentFile = "primeiro-turno.simsave.json";
		save.FileSelected += path => Perform(() =>
		{
			_session.SaveCopy(path);
			return "Cópia salva.";
		});
		AddButton(pause, "Voltar ao bairro", () => SetPaused(false));
		AddButton(pause, "Carregar partida…", () => open.PopupCenteredRatio(0.7f));
		_saveButton = AddButton(pause, "Salvar cópia…", () => save.PopupCenteredRatio(0.7f));
		_cancelShiftButton = AddButton(pause, "Encerrar turno", () => Perform(() =>
		{
			bool carryingGoods = _session.Cargo > 0;
			_session.CancelShift();
			return carryingGoods ? "Turno encerrado. A carga voltou à expedição." : "Turno encerrado.";
		}));
		BuildStudioPanel(screen);
		BuildConstructionPanel(screen);
		BuildMarketsPanel(screen);
	}

	private FileDialog CreateDialog(FileDialog.FileModeEnum mode)
	{
		var dialog = new FileDialog { Access = FileDialog.AccessEnum.Filesystem, FileMode = mode };
		dialog.CurrentDir = ProjectSettings.GlobalizePath("user://");
		dialog.AddFilter("*.json", "Partidas JSON");
		AddChild(dialog);
		return dialog;
	}

	private static Label MakeLabel(string caption, int size, Color color)
	{
		var label = new Label { Text = caption, MouseFilter = Control.MouseFilterEnum.Ignore };
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	private static Button AddButton(Container container, string title, Action action)
	{
		var button = new Button { Text = title, CustomMinimumSize = new Vector2(208, 38) };
		button.Pressed += action;
		container.AddChild(button);
		return button;
	}

	private static VBoxContainer AddOverlay(Control screen, Control.LayoutPreset anchor, Vector2 offset)
	{
		var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		var style = new StyleBoxFlat
		{
			BgColor = new Color("#142823ed"),
			ContentMarginLeft = 14,
			ContentMarginRight = 14,
			ContentMarginTop = 10,
			ContentMarginBottom = 12,
		};
		style.SetCornerRadiusAll(8);
		panel.AddThemeStyleboxOverride("panel", style);
		screen.AddChild(panel);
		panel.SetAnchorsAndOffsetsPreset(anchor);
		panel.Position += offset;
		var body = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		body.AddThemeConstantOverride("separation", 5);
		panel.AddChild(body);
		return body;
	}

	private void BuildDistrict()
	{
		var environment = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Color,
			BackgroundColor = new Color("#9fc5ca"),
			AmbientLightSource = Godot.Environment.AmbientSource.Color,
			AmbientLightColor = new Color("#e1eddd"),
			AmbientLightEnergy = 0.47f,
		};
		AddChild(new WorldEnvironment { Environment = environment });
		AddChild(new DirectionalLight3D
		{
			RotationDegrees = new Vector3(-52, -32, 0),
			LightEnergy = 0.63f,
			ShadowEnabled = true,
		});
		Box(new Vector3(0, -0.15f, 1), new Vector3(24, 0.25f, 24), "#969584");
		Box(new Vector3(0, -0.013f, 1), new Vector3(3.2f, 0.04f, 20), "#c4bb9d");
		Box(new Vector3(0, -0.008f, -2.35f), new Vector3(19, 0.045f, 2.6f), "#b9ae91");

		Box(new Vector3(-6, 1.55f, -6.2f), new Vector3(7.1f, 3.2f, 4.2f), "#375c52", solid: true);
		Box(new Vector3(-6, 3.15f, -6.2f), new Vector3(7.4f, 0.25f, 4.5f), "#234139");
		Box(new Vector3(-5.7f, 0.55f, -3.7f), new Vector3(2.45f, 1.12f, 0.8f), "#9a6849", solid: true);
		Box(new Vector3(-6.35f, 1.35f, -3.68f), new Vector3(0.6f, 0.45f, 0.5f), "#d2a46d");
		Box(new Vector3(-5.55f, 1.32f, -3.68f), new Vector3(0.65f, 0.38f, 0.55f), "#c28d56");
		Sign("ARMAZÉM", new Vector3(-5.7f, 2.42f, -3.99f), 0.009f);

		Box(new Vector3(5.4f, 1.37f, -5.65f), new Vector3(6.25f, 2.8f, 3.15f), "#b88454", solid: true);
		Box(new Vector3(5.4f, 2.72f, -4.3f), new Vector3(6.5f, 0.24f, 1.7f), "#dfb967");
		Box(new Vector3(5.2f, 0.56f, -3.75f), new Vector3(2.5f, 1.12f, 0.7f), "#7c553f", solid: true);
		Box(new Vector3(5.55f, 1.25f, -3.72f), new Vector3(0.8f, 0.22f, 0.5f), "#dde0a1");
		Sign("MERCADO", new Vector3(5.2f, 2.33f, -3.97f), 0.009f);

		Box(new Vector3(-1.5f, 1, 0.05f), new Vector3(0.14f, 2.05f, 0.14f), "#456056", solid: true);
		Box(new Vector3(-1.5f, 1.53f, 0.16f), new Vector3(2.55f, 0.9f, 0.12f), "#436c58", solid: true);
		Sign("EMPREGOS", new Vector3(-1.5f, 1.55f, 0.28f));
		Box(new Vector3(0, 1.4f, 10.45f), new Vector3(4.5f, 2.85f, 2.3f), "#9c725e", solid: true);
		Box(new Vector3(0, 2.85f, 10.45f), new Vector3(4.85f, 0.23f, 2.65f), "#61483e");
		Sign("CASA", new Vector3(0, 2.05f, 9.22f));

		Box(new Vector3(-11.9f, 0.58f, 1), new Vector3(0.25f, 1.2f, 23), "#5d6b54", solid: true);
		Box(new Vector3(11.9f, 0.58f, 1), new Vector3(0.25f, 1.2f, 23), "#5d6b54", solid: true);
		Box(new Vector3(0, 0.58f, -10.2f), new Vector3(24, 1.2f, 0.25f), "#5d6b54", solid: true);
		Box(new Vector3(0, 0.58f, 12.2f), new Vector3(24, 1.2f, 0.25f), "#5d6b54", solid: true);

		_player = new CharacterBody3D { Position = Spawn, MotionMode = CharacterBody3D.MotionModeEnum.Floating };
		AddChild(_player);
		_player.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.34f, Height = 1.76f } });
		_camera = new Camera3D { Position = new Vector3(0, 0.63f, 0), Current = true, Fov = 75 };
		_player.AddChild(_camera);
		_car = GD.Load<PackedScene>("res://DistrictCar.tscn").Instantiate<DistrictCar>();
		AddChild(_car);

		_professionStations = new Node3D { Name = "PostosDeTrabalho", Visible = false };
		AddChild(_professionStations);
		Box(Pickup + new Vector3(0, 0.4f, -0.58f), new Vector3(1.47f, 0.8f, 0.72f), "#977251", parent: _professionStations);
		Box(Pickup + new Vector3(0, 0.99f, -0.58f), new Vector3(0.52f, 0.37f, 0.53f), "#cbad79", parent: _professionStations);
		Sign("EXPEDIÇÃO", Pickup + new Vector3(0, 1.54f, -0.22f), 0.007f, _professionStations);
		Box(Delivery + new Vector3(0, 0.38f, -0.58f), new Vector3(1.26f, 0.76f, 0.72f), "#93683f", parent: _professionStations);
		Sign("RECEPÇÃO", Delivery + new Vector3(0, 1.43f, -0.22f), 0.007f, _professionStations);
	}

	private void Sign(string caption, Vector3 position, float pixelSize = 0.005f, Node3D? parent = null) => (parent ?? this).AddChild(new Label3D
	{
		Text = caption,
		Position = position,
		FontSize = 42,
		OutlineSize = 6,
		PixelSize = pixelSize,
		Modulate = Ink,
		Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
	});

	private void Box(Vector3 position, Vector3 size, string color, bool solid = false, Node3D? parent = null)
	{
		var mesh = new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = size },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = 0.92f },
		};
		if (solid)
		{
			var body = new StaticBody3D { Position = position };
			(parent ?? this).AddChild(body);
			body.AddChild(mesh);
			body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
			return;
		}

		mesh.Position = position;
		(parent ?? this).AddChild(mesh);
	}

	private void RunLoopTest(string[] args)
	{
		try
		{
			if (args.Length != 4)
			{
				throw new ArgumentException("Usage: --play-loop <demo> <mid-shift> <completed>");
			}

			_session.Open(args[1]);
			if (_session.BuyProvision())
			{
				throw new InvalidOperationException("The fixture allowed a purchase without money or stock.");
			}

			_session.AcceptShift();
			_session.SaveCopy(args[2]);
			_session.Open(args[2]);
			if (!_session.OnShift || _session.Day != 0)
			{
				throw new InvalidOperationException("The mid-shift save did not preserve the open contract and day.");
			}

			var (paid, promised, _) = _session.CompleteShift();
			if (paid != promised || _session.OnShift || _session.Day != 1)
			{
				throw new InvalidOperationException("The shift did not settle.");
			}

			var stock = _session.Stock;
			var price = _session.Price;
			var balance = _session.Balance;
			if (!_session.BuyProvision() || _session.Pantry.Available != 1
				|| _session.Stock != stock - 1 || _session.Balance != balance - price)
			{
				throw new InvalidOperationException("The purchase did not reach the household pantry.");
			}

			_session.Rest();
			if (_session.Pantry.Consumed != 1 || _session.Day != 2)
			{
				throw new InvalidOperationException("The next day did not consume the provision.");
			}

			_session.SaveCopy(args[3]);
			GD.Print($"First shift completed: day {_session.Day}, wage {paid.MinorUnits}, consumed {_session.Pantry.Consumed}");
			GetTree().Quit();
		}
		catch (Exception ex) when (IsWorldError(ex))
		{
			GD.PushError(ex.Message);
			GetTree().Quit(1);
		}
	}

	private static bool IsWorldError(Exception exception) =>
		exception is SnapshotFormatException or IOException or UnauthorizedAccessException
			or ArgumentException or InvalidOperationException or OverflowException;

	private static string DisplayMoney(Money money) =>
		(money.MinorUnits / 100m).ToString("N2", CultureInfo.GetCultureInfo("pt-BR")) + " " + money.Currency.Code;
}
