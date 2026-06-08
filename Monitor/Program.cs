using System;
using Communicator;
using DataModel;

namespace Monitor
{
	class Program
	{
		static void Main(string[] args)
		{
			Console.WriteLine("Monitor retea – control pompe M43");
			Console.WriteLine("Ascult TCP 127.0.0.1:3000, trimite catre Web API...");
			var receiver = new Receiver("127.0.0.1", 3000);
			receiver.DataReceived += ReceivedSomeData;
			receiver.StartListen();
		}

		static void ReceivedSomeData(object sender, EventArgs e)
		{
			try
			{
				var json = sender.ToString();
				var status = StatusSerializer.FromJson(json);
				Console.WriteLine(
					$"[{status.StateChangedDate:HH:mm:ss}] {status.State} | P: {status.PressureVolts:F1}V | " +
					$"Pompe: {(status.Pump1Running ? 1 : 0)}{(status.Pump2Running ? 1 : 0)}{(status.Pump3Running ? 1 : 0)}{(status.Pump4Running ? 1 : 0)} | " +
					$"Alarm: {status.AlarmActive}");

				HttpHelper.PostDataToWebAPI(status);
			}
			catch (Exception ex)
			{
				Console.WriteLine("Eroare procesare: " + ex.Message);
			}
		}
	}
}
