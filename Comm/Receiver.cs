using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Communicator
{
	public class Receiver
	{
		readonly TcpListener _receiver;
		readonly StringBuilder _buffer = new StringBuilder();

		public EventHandler DataReceived;

		public Receiver(string ipAddress, int portNumber)
		{
			_receiver = new TcpListener(IPAddress.Parse(ipAddress), portNumber);
		}

		public void StartListen()
		{
			try
			{
				_receiver.Start();
				byte[] bytes = new byte[4096];

				while (true)
				{
					Console.WriteLine("Asteptare conexiune... ");
					TcpClient client = _receiver.AcceptTcpClient();
					Console.WriteLine("Conectat!");

					NetworkStream stream = client.GetStream();
					_buffer.Clear();

					int i;
					while ((i = stream.Read(bytes, 0, bytes.Length)) != 0)
					{
						_buffer.Append(Encoding.UTF8.GetString(bytes, 0, i));
						ProcessBuffer();
					}

					client.Close();
				}
			}
			catch (Exception ex)
			{
				Console.WriteLine(ex.ToString());
			}
		}

		void ProcessBuffer()
		{
			while (true)
			{
				string text = _buffer.ToString();
				int newline = text.IndexOf('\n');
				if (newline < 0)
					break;

				string message = text.Substring(0, newline).Trim();
				_buffer.Remove(0, newline + 1);

				if (!string.IsNullOrEmpty(message) && DataReceived != null)
					DataReceived(message, null);
			}
		}
	}
}
