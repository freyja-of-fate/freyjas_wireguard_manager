using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using FreyjasWireGuardManager.Models;
using FreyjasWireGuardManager.Services;

namespace FreyjasWireGuardManager.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly WireGuardService _wgService;
        private readonly KillSwitchService _killSwitchService;
        private readonly AppStateService _stateService;

        private string _status = "Checking...";
        private ServerInfo? _server;
        private bool _isBusy;
        private string _errorMessage = "";
        private bool _killSwitchEnabled;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Status
        {
            get => _status;
            set { _status = value; OnPropertyChanged(nameof(Status)); }
        }

        public string ServerName => _server?.Name ?? "None";

        public bool IsBusy
        {
            get => _isBusy;
            set { _isBusy = value; OnPropertyChanged(nameof(IsBusy)); }
        }

        public string ErrorMessage
        {
            get => _errorMessage;
            set { _errorMessage = value; OnPropertyChanged(nameof(ErrorMessage)); }
        }

        public bool KillSwitchEnabled
        {
            get => _killSwitchEnabled;
            set
            {
                if (_killSwitchEnabled != value)
                {
                    _killSwitchEnabled = value;
                    OnPropertyChanged(nameof(KillSwitchEnabled));
                    OnPropertyChanged(nameof(KillSwitchStatusText));
                    _ = ToggleKillSwitch(value);
                }
            }
        }

        public string KillSwitchStatusText => KillSwitchEnabled ? "ON" : "OFF";

        public RelayCommand ConnectCommand { get; }
        public RelayCommand DisconnectCommand { get; }
        public RelayCommand RefreshCommand { get; }
        public RelayCommand CreateTunnelCommand { get; }
        public RelayCommand DeleteTunnelCommand { get; }

        public MainViewModel(
            WireGuardService wgService,
            KillSwitchService killSwitchService,
            AppStateService stateService)
        {
            _wgService = wgService;
            _killSwitchService = killSwitchService;
            _stateService = stateService;

            ConnectCommand = new RelayCommand(Connect, CanConnect);
            DisconnectCommand = new RelayCommand(Disconnect, CanDisconnect);
            RefreshCommand = new RelayCommand(Refresh);
            CreateTunnelCommand = new RelayCommand(CreateTunnel, CanCreateTunnel);
            DeleteTunnelCommand = new RelayCommand(DeleteTunnel, CanDeleteTunnel);

            LoadSavedState();
            Refresh();
        }

        private void LoadSavedState()
        {
            var state = _stateService.Load();

            if (!string.IsNullOrEmpty(state.SelectedServerPath))
            {
                if (File.Exists(state.SelectedServerPath))
                {
                    _server = new ServerInfo
                    {
                        Name = state.SelectedServerName ?? "Unknown",
                        ConfigPath = state.SelectedServerPath,
                        DisplayName = state.SelectedServerDisplayName ?? state.SelectedServerName ?? "Unknown"
                    };
                }
                else if (_wgService.IsRunning())
                {
                    _server = new ServerInfo
                    {
                        Name = "Unknown",
                        ConfigPath = "",
                        DisplayName = "Unknown (config removed)"
                    };
                }
            }
            else if (_wgService.IsRunning())
            {
                _server = new ServerInfo
                {
                    Name = "Unknown",
                    ConfigPath = "",
                    DisplayName = "Unknown (external)"
                };
            }

            OnPropertyChanged(nameof(ServerName));
        }

        private void SaveState()
        {
            var state = new AppState
            {
                SelectedServerPath = _server?.ConfigPath,
                SelectedServerName = _server?.Name,
                SelectedServerDisplayName = _server?.DisplayName
            };

            _stateService.Save(state);
        }

        private bool CanConnect()
        {
            return _wgService.ServiceExists() && !_wgService.IsRunning() && !IsBusy && _server != null && !string.IsNullOrEmpty(_server.ConfigPath);
        }

        private bool CanDisconnect()
        {
            return _wgService.IsRunning() && !IsBusy;
        }

        private bool CanCreateTunnel()
        {
            return !_wgService.ServiceExists() && !IsBusy;
        }

        private bool CanDeleteTunnel()
        {
            return _wgService.ServiceExists() && !IsBusy && !_wgService.IsRunning();
        }

        public void Refresh()
        {
            Status = _wgService.GetStatus();
            _killSwitchEnabled = _killSwitchService.IsEnabled();
            OnPropertyChanged(nameof(KillSwitchEnabled));
            OnPropertyChanged(nameof(KillSwitchStatusText));

            if (_wgService.IsRunning() && _server == null)
            {
                _server = new ServerInfo
                {
                    Name = "Unknown",
                    ConfigPath = "",
                    DisplayName = "Unknown (external)"
                };
                OnPropertyChanged(nameof(ServerName));
            }

            RefreshCommands();
        }

        private void RefreshCommands()
        {
            ConnectCommand.RaiseCanExecuteChanged();
            DisconnectCommand.RaiseCanExecuteChanged();
            CreateTunnelCommand.RaiseCanExecuteChanged();
            DeleteTunnelCommand.RaiseCanExecuteChanged();
        }

        public void SetServer(ServerInfo server)
        {
            _server = server;
            OnPropertyChanged(nameof(ServerName));
            SaveState();

            try
            {
                _wgService.ApplyConfig(server.ConfigPath);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error: {ex.Message}";
            }

            RefreshCommands();
        }

        private async Task ToggleKillSwitch(bool enable)
        {
            IsBusy = true;
            RefreshCommands();

            await Task.Run(async () =>
            {
                try
                {
                    if (enable)
                    {
                        await _killSwitchService.EnableAsync();
                    }
                    else
                    {
                        await _killSwitchService.DisableAsync();
                    }

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        Refresh();
                    });
                }
                catch (Exception ex)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        ErrorMessage = $"Kill switch error: {ex.Message}";
                        _killSwitchEnabled = !enable;
                        OnPropertyChanged(nameof(KillSwitchEnabled));
                        OnPropertyChanged(nameof(KillSwitchStatusText));
                    });
                }
                finally
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        IsBusy = false;
                        RefreshCommands();
                    });
                }
            });
        }

        private void Connect()
        {
            if (_server == null || string.IsNullOrEmpty(_server.ConfigPath)) return;

            IsBusy = true;
            RefreshCommands();

            Task.Run(() =>
            {
                try
                {
                    File.Copy(_server.ConfigPath, AppSettings.FWGConfigPath, overwrite: true);
                    _wgService.StartTunnel();

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        Refresh();
                    });
                }
                catch (Exception ex)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        ErrorMessage = $"Error: {ex.Message}";
                    });
                }
                finally
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        IsBusy = false;
                        RefreshCommands();
                    });
                }
            });
        }

        private void Disconnect()
        {
            IsBusy = true;
            RefreshCommands();

            Task.Run(() =>
            {
                try
                {
                    _wgService.StopTunnel();

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        Refresh();
                    });
                }
                catch (Exception ex)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        ErrorMessage = $"Error: {ex.Message}";
                    });
                }
                finally
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        IsBusy = false;
                        RefreshCommands();
                    });
                }
            });
        }

        private void CreateTunnel()
        {
            IsBusy = true;
            RefreshCommands();

            Task.Run(() =>
            {
                try
                {
                    if (!File.Exists(AppSettings.FWGConfigPath))
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            ErrorMessage = "Select a server first.";
                        });
                        return;
                    }

                    _wgService.CreateTunnel(AppSettings.FWGConfigPath);

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        Refresh();
                    });
                }
                catch (Exception ex)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        ErrorMessage = $"Error: {ex.Message}";
                    });
                }
                finally
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        IsBusy = false;
                        RefreshCommands();
                    });
                }
            });
        }

        private void DeleteTunnel()
        {
            IsBusy = true;
            ErrorMessage = "";
            RefreshCommands();

            Task.Run(() =>
            {
                try
                {
                    _wgService.RemoveTunnel();

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        Refresh();
                        ErrorMessage = "";
                    });
                }
                catch (Exception ex)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        ErrorMessage = $"Error: {ex.Message}";
                    });
                }
                finally
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        IsBusy = false;
                        RefreshCommands();
                    });
                }
            });
        }

        protected void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public class RelayCommand : ICommand
    {
        private readonly Action _execute;
        private readonly Func<bool>? _canExecute;

        public event EventHandler? CanExecuteChanged;

        public RelayCommand(Action execute, Func<bool>? canExecute = null)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;
        public void Execute(object? parameter) => _execute();

        public void RaiseCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}