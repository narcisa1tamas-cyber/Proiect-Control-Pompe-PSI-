using System.Windows;
using System.Windows.Controls;

namespace Simulator
{
	public partial class Pompe : UserControl
	{
		readonly PumpViewModel _vm;

		public Pompe()
		{
			InitializeComponent();
			_vm = new PumpViewModel();
			DataContext = _vm;
		}

		void Start_Click(object sender, RoutedEventArgs e)
		{
			if (!_vm.TryInit(out string error))
				MessageBox.Show(error, "Conexiune Monitor", MessageBoxButton.OK, MessageBoxImage.Warning);
		}

		void EinOn_Click(object sender, RoutedEventArgs e) => _vm.TurnSystemOn();

		void S0_Click(object sender, RoutedEventArgs e) => _vm.StopAllPumpsS0();

		void S1_Click(object sender, RoutedEventArgs e) => _vm.StopPumpByButton(0);

		void S2_Click(object sender, RoutedEventArgs e) => _vm.StopPumpByButton(1);

		void S3_Click(object sender, RoutedEventArgs e) => _vm.StopPumpByButton(2);

		void S4_Click(object sender, RoutedEventArgs e) => _vm.StopPumpByButton(3);

		void Auto_Click(object sender, RoutedEventArgs e) => _vm.SetAutoMode();

		void Manual_Click(object sender, RoutedEventArgs e) => _vm.SetManualMode();

		void AusOff_Click(object sender, RoutedEventArgs e) => _vm.TurnSystemOff();
	}
}
