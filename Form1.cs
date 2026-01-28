using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

namespace ble
{
    public partial class Form1 : Form
    {
        // Elementy interfejsu (UI)
        private Button btnScan;
        private ListBox listDevices;
        private Button btnConnect;
        private TextBox txtData;
        private Button btnSend;
        private RichTextBox txtLog;
        private Label lblStatus;

        // Zmienne BLE
        private BluetoothLEAdvertisementWatcher watcher;
        private BluetoothLEDevice connectedDevice;
        private GattCharacteristic writeCharacteristic;
        private List<ulong> foundDevicesAddresses = new List<ulong>();

        public Form1()
        {
            // 1. Budowanie interfejsu (zamiast designera)
            SetupUI();
            
            // 2. Inicjalizacja BLE (pkt II.2.a)
            InitializeBleWatcher();
        }

        private void SetupUI()
        {
            this.Text = "Laboratorium BLE - VS Code";
            this.Size = new Size(500, 600);

            btnScan = new Button() { Text = "Skanuj", Location = new Point(20, 20), Width = 100 };
            btnScan.Click += BtnScan_Click;

            listDevices = new ListBox() { Location = new Point(20, 60), Size = new Size(440, 150) };

            btnConnect = new Button() { Text = "Połącz", Location = new Point(20, 220), Width = 100 };
            btnConnect.Click += BtnConnect_Click;

            lblStatus = new Label() { Text = "Status: Rozłączony", Location = new Point(130, 225), AutoSize = true };

            txtData = new TextBox() { Text = "Witaj swiecie", Location = new Point(20, 260), Width = 330 };
            
            btnSend = new Button() { Text = "Wyślij", Location = new Point(360, 258), Width = 100 };
            btnSend.Click += BtnSend_Click;

            txtLog = new RichTextBox() { Location = new Point(20, 300), Size = new Size(440, 240), ReadOnly = true };

            // Dodanie elementów do okna
            this.Controls.Add(btnScan);
            this.Controls.Add(listDevices);
            this.Controls.Add(btnConnect);
            this.Controls.Add(lblStatus);
            this.Controls.Add(txtData);
            this.Controls.Add(btnSend);
            this.Controls.Add(txtLog);
        }

        // --- LOGIKA BLE ---

        private void InitializeBleWatcher()
        {
            watcher = new BluetoothLEAdvertisementWatcher();
            watcher.ScanningMode = BluetoothLEScanningMode.Active;
            watcher.Received += OnAdvertisementReceived;
            Log("Gotowy. Kliknij Skanuj.");
        }

        // pkt II.2.b - Skanowanie
        private void BtnScan_Click(object? sender, EventArgs e)
        {
            if (watcher.Status == BluetoothLEAdvertisementWatcherStatus.Started)
            {
                watcher.Stop();
                btnScan.Text = "Skanuj";
                Log("Zatrzymano skanowanie.");
            }
            else
            {
                watcher.Start();
                listDevices.Items.Clear();
                foundDevicesAddresses.Clear();
                btnScan.Text = "Stop";
                Log("Skanowanie...");
            }
        }

        private void OnAdvertisementReceived(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args)
        {
            if (!foundDevicesAddresses.Contains(args.BluetoothAddress) && !string.IsNullOrEmpty(args.Advertisement.LocalName))
            {
                foundDevicesAddresses.Add(args.BluetoothAddress);
                this.Invoke((MethodInvoker)delegate {
                    listDevices.Items.Add($"{args.Advertisement.LocalName} [{args.BluetoothAddress}]");
                });
            }
        }

        // pkt II.2.c - Łączenie
        private async void BtnConnect_Click(object? sender, EventArgs e)
        {
            if (listDevices.SelectedIndex == -1) { MessageBox.Show("Wybierz urządzenie!"); return; }

            watcher.Stop();
            btnScan.Text = "Skanuj";

            try
            {
                string addrStr = listDevices.SelectedItem.ToString().Split('[')[1].Replace("]", "");
                ulong addr = ulong.Parse(addrStr);

                Log($"Łączenie z {addr}...");
                connectedDevice = await BluetoothLEDevice.FromBluetoothAddressAsync(addr);

                if (connectedDevice == null) { Log("Błąd połączenia."); return; }

                lblStatus.Text = "Połączono: " + connectedDevice.Name;
                Log("Szukanie usług...");

                var services = await connectedDevice.GetGattServicesAsync();
                if (services.Status == GattCommunicationStatus.Success)
                {
                    foreach (var service in services.Services)
                    {
                        var chars = await service.GetCharacteristicsAsync();
                        foreach (var ch in chars.Characteristics)
                        {
                            // Szukamy cechy do zapisu
                            if (ch.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Write) ||
                                ch.CharacteristicProperties.HasFlag(GattCharacteristicProperties.WriteWithoutResponse))
                            {
                                writeCharacteristic = ch;
                                Log($"Znaleziono (Write): {ch.Uuid}");
                                break;
                            }
                        }
                        if (writeCharacteristic != null) break;
                    }
                }

                if (writeCharacteristic == null) Log("Nie znaleziono usługi do zapisu!");
                else Log("Gotowy do wysyłania.");
            }
            catch (Exception ex)
            {
                Log("Błąd: " + ex.Message);
            }
        }

        // pkt II.2.d - Wysyłanie
        private async void BtnSend_Click(object? sender, EventArgs e)
        {
            if (writeCharacteristic == null) { MessageBox.Show("Nie połączono lub brak cechy do zapisu."); return; }

            var writer = new DataWriter();
            writer.WriteString(txtData.Text);

            try
            {
                var res = await writeCharacteristic.WriteValueAsync(writer.DetachBuffer());
                if (res == GattCommunicationStatus.Success) Log($"Wysłano: {txtData.Text}");
                else Log("Błąd wysyłania.");
            }
            catch (Exception ex) { Log("Wyjątek: " + ex.Message); }
        }

        private void Log(string msg)
        {
            if (this.InvokeRequired) this.Invoke((MethodInvoker)delegate { Log(msg); });
            else
            {
                txtLog.AppendText($"{DateTime.Now:T}: {msg}\n");
                txtLog.ScrollToCaret();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            watcher?.Stop();
            connectedDevice?.Dispose();
            base.OnFormClosing(e);
        }
    }
}