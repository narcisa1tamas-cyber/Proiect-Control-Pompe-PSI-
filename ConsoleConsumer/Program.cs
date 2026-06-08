using System;
using Communicator;

namespace ConsoleConsumer
{
	class Program
	{
		static void Main(string[] args)
		{
			Console.WriteLine("Consumator consola – pompe M43 (Ctrl+C pentru iesire)");
			while (true)
			{
				try
				{
					var data = HttpHelper.GetDataFromWebAPI();
					Console.Clear();
					Console.WriteLine($"Evenimente primite: {data.Count}");
					if (data.Count > 0)
					{
						var last = data[data.Count - 1];
						Console.WriteLine($"Ultima stare: {last.State} @ {last.StateChangedDate:HH:mm:ss}");
						Console.WriteLine($"Presiune: {last.PressureVolts:F1} V | Rezervor: {last.TankLevelPercent:F0} %");
						Console.WriteLine(
							$"Pompe: M1={(last.Pump1Running ? "ON" : "off")} M2={(last.Pump2Running ? "ON" : "off")} " +
							$"M3={(last.Pump3Running ? "ON" : "off")} M4={(last.Pump4Running ? "ON" : "off")}");
						Console.WriteLine($"Alarmă: {(last.AlarmActive ? "DA" : "nu")}");
					}
				}
				catch (Exception ex)
				{
					Console.WriteLine("Eroare: " + ex.Message);
					Console.WriteLine("Porniti Web API pe http://localhost:49570");
				}
				System.Threading.Thread.Sleep(2000);
			}
		}
	}
}
