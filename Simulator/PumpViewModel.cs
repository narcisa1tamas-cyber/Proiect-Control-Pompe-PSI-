using System;
using System.ComponentModel;
using System.Linq;
using System.Media;
using Communicator;
using DataModel;

namespace Simulator
{
	/// <summary>
	/// Logică proces M43 conform descrierilor funcționale I și II din tema de laborator.
	/// </summary>
	class PumpViewModel : INotifyPropertyChanged
	{
		// U1: presiune 0–10 V; consignă reglare prin B2 (derivat din U1)
		const double PressureSetpointVolts = 5.0;
		const double PressureHysteresis = 0.25;
		const double TickSeconds = 0.1;
		const double RegulationDelaySeconds = 1.0;
		const double AlarmDurationSeconds = 5.0;
		const double AlarmBeepIntervalSeconds = 1.0;

		// B1 – senzor partea superioară rezervor (rezervă siguranță față de B2)
		const double B1_TopLevelPercent = 92.0;
		const double B3_HighLevelPercent = 90.0;
		const double B4_LowLevelPercent = 10.0;

		public event PropertyChangedEventHandler PropertyChanged;

		readonly BackgroundWorker _worker = new BackgroundWorker();
		Sender _networkSender;
		ProcessState _processState = ProcessState.Off;
		DateTime _lastNetworkSend = DateTime.MinValue;
		DateTime _lastPumpChange = DateTime.MinValue;

		readonly bool[] _pumpRunning = new bool[4];
		readonly bool[] _pumpAvailable = new bool[] { true, true, true, true };
		readonly DateTime[] _runSince = new DateTime[4];
		readonly DateTime[] _idleSince = new DateTime[4];

		double _tankLevelPercent = 55;
		double _pressureVolts = 4.5;
		double _dischargePercent = 30;
		double _belowSetpointAccum;
		double _aboveSetpointAccum;
		double _alarmRemainingSeconds;
		double _alarmBeepAccum;
		bool _initialized;
		bool _systemOn;
		bool _b1AlarmLatched;

		public PumpViewModel()
		{
			var now = DateTime.UtcNow;
			for (int i = 0; i < 4; i++)
				_idleSince[i] = now;
		}

		public bool TryInit(out string errorMessage)
		{
			errorMessage = null;
			if (_initialized)
				return true;

			try
			{
				_networkSender = new Sender("127.0.0.1", 3000);
				_worker.DoWork += Worker_DoWork;
				_worker.RunWorkerAsync();
				_initialized = true;
				return true;
			}
			catch (Exception ex)
			{
				errorMessage = "Nu mă pot conecta la Monitor (port 3000). Porniți mai întâi proiectul Monitor.\n\n" + ex.Message;
				return false;
			}
		}

		void Worker_DoWork(object sender, DoWorkEventArgs e)
		{
			while (true)
			{
				Tick();
				System.Threading.Thread.Sleep((int)(TickSeconds * 1000));
			}
		}

		void Tick()
		{
			if (!_initialized)
				return;

			if (_alarmRemainingSeconds > 0)
			{
				_alarmRemainingSeconds -= TickSeconds;
				_alarmBeepAccum += TickSeconds;
				if (_alarmBeepAccum >= AlarmBeepIntervalSeconds)
				{
					PlayAlarmSound();
					_alarmBeepAccum = 0;
				}

				if (_alarmRemainingSeconds <= 0)
				{
					OnPropertyChanged(nameof(AlarmActive));
					OnPropertyChanged(nameof(AlarmVisible));
					if (SystemOn)
						SetProcessState(ProcessState.Auto);
				}
			}

			if (SystemOn && _processState != ProcessState.Alarm)
				SimulatePlant(TickSeconds);

			UpdateSensors();

			// B1 activ → alarmă sonoră 5 s (o singură declanșare per activare B1)
			if (SystemOn && B1_SafetyTopActive && !_b1AlarmLatched && _alarmRemainingSeconds <= 0)
				TriggerAlarm();

			if (_processState == ProcessState.Auto && SystemOn && !AlarmActive)
				RunAutomaticRegulation(TickSeconds);

			MaybeSendStatus();
		}

		void SimulatePlant(double dt)
		{
			int runningCount = _pumpRunning.Count(p => p);
			double dischargeFactor = _dischargePercent / 100.0;

			_tankLevelPercent += runningCount * 1.2 * dt;
			_tankLevelPercent -= dischargeFactor * 1.5 * dt;
			_tankLevelPercent = Clamp(_tankLevelPercent, 0, 100);

			_pressureVolts += runningCount * 0.9 * dt;
			_pressureVolts -= dischargeFactor * 0.7 * dt;
			if (runningCount == 0)
				_pressureVolts -= 0.15 * dt;
			_pressureVolts = Clamp(_pressureVolts, 0, 10);
		}

		void UpdateSensors()
		{
			// Aliniază pragurile la valoarea afișată în UI (F0), evitând cazul-limită în care
			// se vede 92% dar valoarea internă e 91.5..91.9 și B1 nu se activează.
			var displayedTankPercent = Math.Round(_tankLevelPercent, 0, MidpointRounding.AwayFromZero);

			// B1: partea superioară a rezervorului (nu presiune)
			B1_SafetyTopActive = displayedTankPercent >= B1_TopLevelPercent;
			// B2: sub consignă → cerere de pornire pompă (presiune U1)
			B2_PressureBelowSetpoint = _pressureVolts < PressureSetpointVolts - PressureHysteresis;
			B3_HighLevel = displayedTankPercent >= B3_HighLevelPercent;
			B4_LowLevel = displayedTankPercent <= B4_LowLevelPercent;

			// Rearmează alarma doar după ce B1 a revenit inactiv.
			if (!B1_SafetyTopActive)
				_b1AlarmLatched = false;

			OnPropertyChanged(nameof(PressureVolts));
			OnPropertyChanged(nameof(PressureDisplay));
			OnPropertyChanged(nameof(TankLevelPercent));
			OnPropertyChanged(nameof(TankLevelDisplay));
			OnPropertyChanged(nameof(TankFillHeight));
			OnPropertyChanged(nameof(B1_SafetyTopActive));
			OnPropertyChanged(nameof(B2_PressureBelowSetpoint));
			OnPropertyChanged(nameof(B3_HighLevel));
			OnPropertyChanged(nameof(B4_LowLevel));
			OnPropertyChanged(nameof(B1Visible));
			OnPropertyChanged(nameof(B2Visible));
			OnPropertyChanged(nameof(B3Visible));
			OnPropertyChanged(nameof(B4Visible));
		}

		void RunAutomaticRegulation(double dt)
		{
			if (B4_LowLevel)
			{
				_belowSetpointAccum = 0;
				_aboveSetpointAccum = 0;
				return;
			}

			if (B2_PressureBelowSetpoint)
			{
				_aboveSetpointAccum = 0;
				_belowSetpointAccum += dt;
				if (_belowSetpointAccum >= RegulationDelaySeconds &&
					(DateTime.UtcNow - _lastPumpChange).TotalSeconds >= RegulationDelaySeconds)
				{
					if (TryStartLongestIdlePump())
						_belowSetpointAccum = 0;
				}
			}
			else if (_pressureVolts > PressureSetpointVolts + PressureHysteresis)
			{
				_belowSetpointAccum = 0;
				_aboveSetpointAccum += dt;
				if (_aboveSetpointAccum >= RegulationDelaySeconds &&
					(DateTime.UtcNow - _lastPumpChange).TotalSeconds >= RegulationDelaySeconds)
				{
					if (TryStopLongestRunningPump())
						_aboveSetpointAccum = 0;
				}
			}
			else
			{
				_belowSetpointAccum = 0;
				_aboveSetpointAccum = 0;
			}
		}

		void TriggerAlarm()
		{
			StopAllPumpsInternal();
			_b1AlarmLatched = true;
			_alarmRemainingSeconds = AlarmDurationSeconds;
			_alarmBeepAccum = 0;
			PlayAlarmSound();
			OnPropertyChanged(nameof(AlarmActive));
			OnPropertyChanged(nameof(AlarmVisible));
			SetProcessState(ProcessState.Alarm);
		}

		static void PlayAlarmSound()
		{
			try
			{
				SystemSounds.Exclamation.Play();
			}
			catch
			{
				// ignoră dacă sunetul nu e disponibil
			}
		}

		bool TryStartLongestIdlePump()
		{
			int? index = SelectLongestIdleAvailablePump();
			if (!index.HasValue)
				return false;
			SetPumpRunning(index.Value, true);
			return true;
		}

		bool TryStopLongestRunningPump()
		{
			int? index = SelectLongestRunningPump();
			if (!index.HasValue)
				return false;
			SetPumpRunning(index.Value, false);
			return true;
		}

		int? SelectLongestIdleAvailablePump()
		{
			int? best = null;
			DateTime bestIdle = DateTime.MaxValue;
			for (int i = 0; i < 4; i++)
			{
				if (_pumpRunning[i] || !_pumpAvailable[i])
					continue;
				if (_idleSince[i] < bestIdle)
				{
					bestIdle = _idleSince[i];
					best = i;
				}
			}
			return best;
		}

		int? SelectLongestRunningPump()
		{
			int? best = null;
			DateTime bestRun = DateTime.MaxValue;
			for (int i = 0; i < 4; i++)
			{
				if (!_pumpRunning[i])
					continue;
				if (_runSince[i] < bestRun)
				{
					bestRun = _runSince[i];
					best = i;
				}
			}
			return best;
		}

		void SetPumpRunning(int index, bool running)
		{
			if (_pumpRunning[index] == running)
				return;
			if (running && !_pumpAvailable[index])
				return;

			var now = DateTime.UtcNow;
			_pumpRunning[index] = running;
			if (running)
				_runSince[index] = now;
			else
				_idleSince[index] = now;

			_lastPumpChange = now;
			NotifyPumpProperties(index);
		}

		void NotifyPumpProperties(int index)
		{
			switch (index)
			{
				case 0:
					OnPropertyChanged(nameof(Pump1Running));
					OnPropertyChanged(nameof(Pump1Available));
					OnPropertyChanged(nameof(Q1Visible));
					OnPropertyChanged(nameof(H1Visible));
					break;
				case 1:
					OnPropertyChanged(nameof(Pump2Running));
					OnPropertyChanged(nameof(Pump2Available));
					OnPropertyChanged(nameof(Q2Visible));
					OnPropertyChanged(nameof(H2Visible));
					break;
				case 2:
					OnPropertyChanged(nameof(Pump3Running));
					OnPropertyChanged(nameof(Pump3Available));
					OnPropertyChanged(nameof(Q3Visible));
					OnPropertyChanged(nameof(H3Visible));
					break;
				case 3:
					OnPropertyChanged(nameof(Pump4Running));
					OnPropertyChanged(nameof(Pump4Available));
					OnPropertyChanged(nameof(Q4Visible));
					OnPropertyChanged(nameof(H4Visible));
					break;
			}
		}

		void NotifyAllPumps()
		{
			for (int i = 0; i < 4; i++)
				NotifyPumpProperties(i);
		}

		/// <summary>S0 – oprește simultan toate pompele (fără a dezactiva disponibilitatea H).</summary>
		public void StopAllPumpsS0()
		{
			StopAllPumpsInternal();
		}

		void StopAllPumpsInternal()
		{
			for (int i = 0; i < 4; i++)
				SetPumpRunning(i, false);
		}

		/// <summary>S1–S4 – oprire individuală; lampa H indică indisponibilitatea.</summary>
		public void StopPumpByButton(int index)
		{
			_pumpAvailable[index] = false;
			SetPumpRunning(index, false);
			NotifyPumpProperties(index);
		}

		public void SetAutoMode()
		{
			if (!SystemOn || AlarmActive)
				return;
			SetProcessState(ProcessState.Auto);
		}

		public void SetManualMode()
		{
			if (!SystemOn)
				return;
			SetProcessState(ProcessState.Manual);
		}

		public void TurnSystemOff()
		{
			SystemOn = false;
			StopAllPumpsInternal();
			_belowSetpointAccum = 0;
			_aboveSetpointAccum = 0;
			SetProcessState(ProcessState.Off);
		}

		/// <summary>Ein/ON – sistem pornit; resetează disponibilitatea pompelor (H1–H4).</summary>
		public void TurnSystemOn()
		{
			for (int i = 0; i < 4; i++)
			{
				_pumpAvailable[i] = true;
				_idleSince[i] = DateTime.UtcNow;
			}
			NotifyAllPumps();
			SystemOn = true;
			SetProcessState(ProcessState.Auto);
		}

		void SetProcessState(ProcessState state)
		{
			if (_processState == state)
				return;
			_processState = state;
			OnPropertyChanged(nameof(ProcessStateDisplay));
			SendStatusNow();
		}

		ProcessStatusEvent BuildStatusEvent()
		{
			return new ProcessStatusEvent
			{
				State = _processState,
				StateChangedDate = DateTime.Now,
				SystemOn = SystemOn,
				Pump1Running = Pump1Running,
				Pump2Running = Pump2Running,
				Pump3Running = Pump3Running,
				Pump4Running = Pump4Running,
				Pump1Available = Pump1Available,
				Pump2Available = Pump2Available,
				Pump3Available = Pump3Available,
				Pump4Available = Pump4Available,
				B1_SafetyTopActive = B1_SafetyTopActive,
				B2_PressureBelowSetpoint = B2_PressureBelowSetpoint,
				B3_HighLevel = B3_HighLevel,
				B4_LowLevel = B4_LowLevel,
				PressureVolts = Math.Round(_pressureVolts, 2),
				DischargePercent = Math.Round(_dischargePercent, 1),
				TankLevelPercent = Math.Round(_tankLevelPercent, 1),
				AlarmActive = AlarmActive
			};
		}

		void MaybeSendStatus()
		{
			if ((DateTime.UtcNow - _lastNetworkSend).TotalMilliseconds < 400)
				return;
			SendStatusNow();
		}

		void SendStatusNow()
		{
			if (_networkSender == null)
				return;
			_lastNetworkSend = DateTime.UtcNow;
			_networkSender.SendJson(StatusSerializer.ToJson(BuildStatusEvent()));
		}

		static double Clamp(double value, double min, double max)
		{
			if (value < min) return min;
			if (value > max) return max;
			return value;
		}

		void OnPropertyChanged(string prop)
		{
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
		}

		public bool SystemOn
		{
			get => _systemOn;
			set
			{
				_systemOn = value;
				OnPropertyChanged(nameof(SystemOn));
				OnPropertyChanged(nameof(SystemOnDisplay));
			}
		}

		public string SystemOnDisplay => SystemOn ? "Ein / ON" : "Aus / OFF";

		public string ProcessStateDisplay
		{
			get
			{
				switch (_processState)
				{
					case ProcessState.Off: return "Oprit";
					case ProcessState.Manual: return "Manual";
					case ProcessState.Auto: return "Automat";
					case ProcessState.Alarm: return "Alarmă";
					default: return _processState.ToString();
				}
			}
		}

		public double PressureVolts => _pressureVolts;
		public string PressureDisplay => $"{_pressureVolts:F1} V (U1)";
		public double TankLevelPercent => _tankLevelPercent;
		public string TankLevelDisplay => $"{_tankLevelPercent:F0} %";

		public const double TankVisualHeightPx = 280;

		public double TankFillHeight => (_tankLevelPercent / 100.0) * TankVisualHeightPx;

		public double DischargePercent
		{
			get => _dischargePercent;
			set
			{
				_dischargePercent = Clamp(value, 0, 100);
				OnPropertyChanged(nameof(DischargePercent));
			}
		}

		public bool B1_SafetyTopActive { get; private set; }
		public bool B2_PressureBelowSetpoint { get; private set; }
		public bool B3_HighLevel { get; private set; }
		public bool B4_LowLevel { get; private set; }

		public bool AlarmActive => _alarmRemainingSeconds > 0;

		public bool Pump1Running => _pumpRunning[0];
		public bool Pump2Running => _pumpRunning[1];
		public bool Pump3Running => _pumpRunning[2];
		public bool Pump4Running => _pumpRunning[3];

		public bool Pump1Available => _pumpAvailable[0];
		public bool Pump2Available => _pumpAvailable[1];
		public bool Pump3Available => _pumpAvailable[2];
		public bool Pump4Available => _pumpAvailable[3];

		public System.Windows.Visibility Q1Visible => Pump1Running ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;
		public System.Windows.Visibility Q2Visible => Pump2Running ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;
		public System.Windows.Visibility Q3Visible => Pump3Running ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;
		public System.Windows.Visibility Q4Visible => Pump4Running ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;

		public System.Windows.Visibility H1Visible => Pump1Available ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;
		public System.Windows.Visibility H2Visible => Pump2Available ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;
		public System.Windows.Visibility H3Visible => Pump3Available ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;
		public System.Windows.Visibility H4Visible => Pump4Available ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;

		public System.Windows.Visibility AlarmVisible => AlarmActive ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;
		public System.Windows.Visibility B1Visible => B1_SafetyTopActive ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
		public System.Windows.Visibility B2Visible => B2_PressureBelowSetpoint ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
		public System.Windows.Visibility B3Visible => B3_HighLevel ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
		public System.Windows.Visibility B4Visible => B4_LowLevel ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
	}
}
