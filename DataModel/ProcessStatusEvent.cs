using System;

namespace DataModel
{
	/// <summary>
	/// Instantaneu al stării procesului M43 – transmis către Monitor și Web API.
	/// </summary>
	public class ProcessStatusEvent
	{
		public ProcessStatusEvent() { }

		public ProcessStatusEvent(ProcessState state, DateTime stateChangedDate)
		{
			State = state;
			StateChangedDate = stateChangedDate;
		}

		public ProcessState State { get; set; }
		public DateTime StateChangedDate { get; set; }

		public bool SystemOn { get; set; }

		public bool Pump1Running { get; set; }
		public bool Pump2Running { get; set; }
		public bool Pump3Running { get; set; }
		public bool Pump4Running { get; set; }

		public bool Pump1Available { get; set; }
		public bool Pump2Available { get; set; }
		public bool Pump3Available { get; set; }
		public bool Pump4Available { get; set; }

		/// <summary>B1 – senzor siguranță partea superioară a rezervorului.</summary>
		public bool B1_SafetyTopActive { get; set; }
		public bool B2_PressureBelowSetpoint { get; set; }
		public bool B3_HighLevel { get; set; }
		public bool B4_LowLevel { get; set; }

		/// <summary>Presiune simulată U1 (0–10 V).</summary>
		public double PressureVolts { get; set; }

		/// <summary>Debit evacuare Y1 (% din potențiometru).</summary>
		public double DischargePercent { get; set; }

		/// <summary>Nivel rezervor (%).</summary>
		public double TankLevelPercent { get; set; }

		public bool AlarmActive { get; set; }
	}
}
