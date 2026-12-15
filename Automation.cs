using Siemens.Engineering;
using Siemens.Engineering.Compiler;
using Siemens.Engineering.Connection;
using Siemens.Engineering.Download;
using Siemens.Engineering.Download.Configurations;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.SW;
using Siemens.Simatic.Simulation.Runtime;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace FirstPoc
{
    class Program
    {
        static void Main()
        {
            using (PlcSimManager sim = new PlcSimManager(Config.SimInstanceName))
            {
                sim.Initialize();

                using (TiaProjectManager tia = new TiaProjectManager(Config.ProjectPath))
                {
                    tia.OpenProject();
                    tia.FindPlcSoftware(Config.PlcSoftwareName);
                    tia.Compile();
                    tia.PrepareDownload();

                    // Uncomment once download is fully working
                    // tia.Download();

                    sim.Start();

                    TimeSeries input = TimeSeries.LoadCsv(Config.InputCsv);

                    var outputs = new List<SignalColumn>
                    {
                        new SignalColumn(Config.TagC, SignalType.Int16)
                    };

                    var runner = new TimeSeriesRunner(sim);
                    runner.RunStepped(input, outputs, Config.ResultCsv, Config.CycleTime_ns);

                    PlotlyPlotter.WriteHtml(input, outputs, Config.ResultCsv, Config.PlotHtml);

                    sim.Stop();
                }
            }
        }
    }

    static class Config
    {
        public const string SimInstanceName = "plc_test3";
        public const string PlcSoftwareName = "PLC_1";

        public const string TagA = "inA";
        public const string TagB = "inB";
        public const string TagC = "outC";

        public const string ProjectPath =
            @"C:\Users\Schabind\Documents\TIATesting\TIATestv2\first_steps_v20\first_steps_v20.ap20";

        public const string InputCsv = @"C:\Users\Schabind\Documents\TIATesting\AutomaticSmokeTest-main\inputs.csv";
        public const string ResultCsv = @"C:\Users\Schabind\Documents\TIATesting\AutomaticSmokeTest-main\result.csv";
        public const string PlotHtml = @"C:\Users\Schabind\Documents\TIATesting\AutomaticSmokeTest-main\result_plot.html";

        public const long CycleTime_ns = 10_000_000;
    }

    class PlcController
    {
        private readonly PlcSimManager _sim;

        public PlcController(PlcSimManager sim)
        {
            _sim = sim;
        }

        public int ExecuteAddition(int a, int b)
        {
            _sim.WriteInt(Config.TagA, (short)a);
            _sim.WriteInt(Config.TagB, (short)b);

            Thread.Sleep(2000);

            short result = _sim.ReadInt(Config.TagC);
            return result;
        }

        public void RunInteractiveLoop()
        {
            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("ESC = quit, ENTER = continue");

                var key = Console.ReadKey(true);

                if (key.Key == ConsoleKey.Escape)
                    break;

                Console.Write("A: ");
                int a = int.Parse(Console.ReadLine());

                Console.Write("B: ");
                int b = int.Parse(Console.ReadLine());

                int result = ExecuteAddition(a, b);
                Console.WriteLine($"C = {result}");
            }
        }
    }

    class PlcSimManager : IDisposable
    {
        private readonly string _instanceName;
        private IInstance _instance;

        public PlcSimManager(string instanceName)
        {
            _instanceName = instanceName;
        }

        public void Initialize()
        {
            Console.WriteLine("Starting PLCSIM Advanced");

            try
            {
                _instance = SimulationRuntimeManager.RegisterInstance(
                    ECPUType.CPU1511,
                    _instanceName);
            }
            catch (SimulationRuntimeException ex)
                when (ex.Message.Contains("AlreadyExists"))
            {
                Console.WriteLine("Instance already exists. Connecting...");
                _instance = SimulationRuntimeManager.CreateInterface(_instanceName);
            }

            Console.WriteLine($"Instance ID          : {_instance.ID}");
            Console.WriteLine($"State                : {_instance.OperatingState}");
            Console.WriteLine($"Mode                 : {_instance.OperatingMode}");
            Console.WriteLine($"Controller IP        : {_instance.ControllerIP}");
            Console.WriteLine($"Controller Name      : {_instance.ControllerName}");
            Console.WriteLine($"Communication        : {_instance.CommunicationInterface}");
            Console.WriteLine($"CPU Type             : {_instance.CPUType}");

            if (_instance.OperatingState == EOperatingState.Off)
                _instance.PowerOn();
        }

        public void Start()
        {
            Console.WriteLine($"Before Run(): {_instance.OperatingState}");
            _instance.Run();

            for (int i = 0; i < 50; i++)
            {
                if (_instance.OperatingState == EOperatingState.Run)
                    break;

                Thread.Sleep(100);
            }

            Console.WriteLine($"After Run(): {_instance.OperatingState}");

            if (_instance.OperatingState != EOperatingState.Run)
                throw new Exception("Die virtuelle SPS ist nicht in RUN.");

            _instance.UpdateTagList();
        }

        public void Stop()
        {
            _instance.Stop();
        }

        public void WriteInt(string tagName, short value)
        {
            var valueData = new SDataValue
            {
                Int16 = value
            };

            _instance.Write(tagName, valueData);
        }

        public short ReadInt(string tagName)
        {
            SDataValue value = _instance.Read(tagName);
            return value.Int16;
        }

        public void WriteValue(string tag, SignalType type, double value)
        {
            switch (type)
            {
                case SignalType.Bool:
                    _instance.WriteBool(tag, value != 0);
                    break;

                case SignalType.Int16:
                    _instance.WriteInt16(tag, checked((short)Math.Round(value)));
                    break;

                case SignalType.Int32:
                    _instance.WriteInt32(tag, checked((int)Math.Round(value)));
                    break;

                case SignalType.Real:
                    _instance.WriteFloat(tag, (float)value);
                    break;

                case SignalType.LReal:
                    _instance.WriteDouble(tag, value);
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public double ReadValue(string tag, SignalType type)
        {
            switch (type)
            {
                case SignalType.Bool:
                    return _instance.ReadBool(tag) ? 1 : 0;

                case SignalType.Int16:
                    return _instance.ReadInt16(tag);

                case SignalType.Int32:
                    return _instance.ReadInt32(tag);

                case SignalType.Real:
                    return _instance.ReadFloat(tag);

                case SignalType.LReal:
                    return _instance.ReadDouble(tag);

                default:
                    throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        private readonly AutoResetEvent _syncPoint = new AutoResetEvent(false);
        private long _plcTime_ns;

        public double PlcTime_s => Interlocked.Read(ref _plcTime_ns) / 1e9;

        public void EnterSteppedMode(long cycleTime_ns)
        {
            Interlocked.Exchange(ref _plcTime_ns, 0);
            _syncPoint.Reset();

            _instance.OnSyncPointReached += OnSyncPointReached;

            _instance.OverwrittenMinimalCycleTime_ns = cycleTime_ns;
            _instance.OperatingMode = EOperatingMode.SingleStep_CT;

            if (!_syncPoint.WaitOne(5000))
                throw new TimeoutException("SPS hat den Single-Step-Modus nicht erreicht.");

            Interlocked.Exchange(ref _plcTime_ns, 0);
        }

        public void Step()
        {
            _syncPoint.Reset();
            _instance.RunToNextSyncPoint();

            if (!_syncPoint.WaitOne(5000))
                throw new TimeoutException("Kein Synchronisationspunkt nach RunToNextSyncPoint().");
        }

        public void ExitSteppedMode()
        {
            _instance.OperatingMode = EOperatingMode.Default;

            try
            {
                _instance.RunToNextSyncPoint();
            }
            catch
            {
            }

            _instance.OnSyncPointReached -= OnSyncPointReached;
        }

        private void OnSyncPointReached(
            IInstance sender,
            ERuntimeErrorCode errorCode,
            DateTime systemTime,
            uint pipId,
            long timeSinceSameSyncPoint_ns,
            long timeSinceAnySyncPoint_ns,
            uint syncPointCount)
        {
            Interlocked.Add(ref _plcTime_ns, timeSinceAnySyncPoint_ns);
            _syncPoint.Set();
        }

        public void Dispose()
        {
            try
            {
                _instance?.Dispose();
            }
            catch
            {
            }

            _syncPoint.Dispose();
        }
    }

    class TiaProjectManager : IDisposable
    {
        private readonly string _projectPath;

        private TiaPortal _tiaPortal;
        private Project _project;

        private PlcSoftware _plcSoftware;
        private DeviceItem _cpuItem;
        private DownloadProvider _downloadProvider;

        public TiaProjectManager(string projectPath)
        {
            _projectPath = projectPath;
        }

        public void OpenProject()
        {
            string targetPath = Path.GetFullPath(_projectPath);

            foreach (TiaPortalProcess process in TiaPortal.GetProcesses())
            {
                var attachedPortal = process.Attach();

                foreach (Project p in attachedPortal.Projects)
                {
                    if (string.Equals(
                        Path.GetFullPath(p.Path.FullName),
                        targetPath,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        _project = p;
                        _tiaPortal = attachedPortal;

                        Console.WriteLine("Connected to already open project.");
                        Console.WriteLine($"Project: {_project.Name}");
                        return;
                    }
                }

                attachedPortal.Dispose();
            }

            _tiaPortal = new TiaPortal(TiaPortalMode.WithUserInterface);

            _project = _tiaPortal.Projects.Open(new FileInfo(_projectPath));

            Console.WriteLine("Opened project.");
            Console.WriteLine($"Project: {_project.Name}");
        }

        public void FindPlcSoftware(string plcName)
        {
            foreach (Device device in _project.Devices)
            {
                foreach (DeviceItem item in device.DeviceItems)
                {
                    var swContainer = item.GetService<SoftwareContainer>();

                    if (swContainer?.Software is PlcSoftware plc && plc.Name == plcName)
                    {
                        _plcSoftware = plc;
                        _cpuItem = item;

                        Console.WriteLine($"PLC Found: {_plcSoftware.Name}");
                        return;
                    }
                }
            }

            throw new Exception($"PLC Software '{plcName}' not found.");
        }

        public void Compile()
        {
            Console.WriteLine("Compiling project...");

            ICompilable compilable = _plcSoftware.GetService<ICompilable>();
            CompilerResult result = compilable.Compile();

            if (result.State == CompilerResultState.Error)
                throw new Exception("Compilation failed.");

            Console.WriteLine($"Compilation finished with state: {result.State}");
        }

        public void PrepareDownload()
        {
            _downloadProvider = _cpuItem.GetService<DownloadProvider>();

            if (_downloadProvider == null)
                throw new Exception("Download provider not found.");

            Console.WriteLine("Download provider acquired.");

            var configuration = _downloadProvider.Configuration;

            foreach (ConfigurationMode availableMode in configuration.Modes)
            {
                Console.WriteLine($"Available Mode: {availableMode.Name}");

                foreach (ConfigurationPcInterface iface in availableMode.PcInterfaces)
                    Console.WriteLine($"Available Interface: {availableMode.Name} / {iface.Name}");
            }

            ConfigurationMode mode = configuration.Modes.Find("PN/IE")
                ?? configuration.Modes.Cast<ConfigurationMode>().FirstOrDefault();

            if (mode == null)
                throw new Exception("Keine Download-Modus-/Schnittstellenkonfiguration gefunden.");

            ConfigurationPcInterface plcSimInterface = mode.PcInterfaces.Cast<ConfigurationPcInterface>()
                .FirstOrDefault(i => i.Name.IndexOf("PLCSIM", StringComparison.OrdinalIgnoreCase) >= 0);

            if (plcSimInterface == null)
                throw new Exception($"Keine PLCSIM-Schnittstelle im Modus '{mode.Name}' gefunden.");

            if (plcSimInterface.TargetInterfaces.Count == 0)
                throw new Exception($"Die Schnittstelle '{plcSimInterface.Name}' hat keine Zielkonfiguration.");

            Console.WriteLine($"Selected Download Mode: {mode.Name}");
            Console.WriteLine($"Selected Interface: {plcSimInterface.Name}");
            Console.WriteLine($"Target Interfaces: {plcSimInterface.TargetInterfaces.Count}");
        }

        public void Download()
        {
            ConnectionConfiguration configuration = _downloadProvider.Configuration;

            ConfigurationMode mode = configuration.Modes.Find("PN/IE")
                ?? configuration.Modes.Cast<ConfigurationMode>().FirstOrDefault();

            if (mode == null)
                throw new Exception("Keine Download-Moduskonfiguration gefunden.");

            ConfigurationPcInterface pcInterface = mode.PcInterfaces.Cast<ConfigurationPcInterface>()
                .FirstOrDefault(i => i.Name.IndexOf("PLCSIM", StringComparison.OrdinalIgnoreCase) >= 0)
                ?? mode.PcInterfaces.Cast<ConfigurationPcInterface>().FirstOrDefault();

            if (pcInterface == null)
                throw new Exception($"Keine PC-Schnittstelle im Modus '{mode.Name}' gefunden.");

            if (pcInterface.TargetInterfaces.Count == 0)
                throw new Exception($"Die Schnittstelle '{pcInterface.Name}' hat kein Download-Ziel.");

            IConfiguration targetConfiguration = pcInterface.TargetInterfaces[0];

            DownloadResult result = _downloadProvider.Download(
                targetConfiguration,
                PreDownloadCallback,
                PostDownloadCallback,
                DownloadOptions.Software);

            Console.WriteLine($"Download Result: {result}");
        }

        public void Dispose()
        {
            try
            {
                _tiaPortal?.Dispose();
            }
            catch
            {
            }
        }

        private static void PreDownloadCallback(DownloadConfiguration cfg)
        {
            Console.WriteLine("Pre-download callback.");
            InspectDownloadConfiguration(cfg);

            if (cfg == null)
                return;

            Console.WriteLine("  (DOWNLOAD) Unterschiedliche Alarm- und Textlisten erkannt:");

            PropertyInfo checkedProperty = cfg.GetType().GetProperty("Checked");
            if (checkedProperty != null)
            {
                checkedProperty.SetValue(cfg, true, null);
                Console.WriteLine("  (DOWNLOAD) Alarme und Textlisten werden übernommen.");
            }
        }

        private static void PostDownloadCallback(DownloadConfiguration cfg)
        {
            Console.WriteLine("Post-download callback.");
            InspectDownloadConfiguration(cfg);
        }

        private static void InspectDownloadConfiguration(DownloadConfiguration cfg)
        {
            if (cfg == null)
            {
                Console.WriteLine("DownloadConfiguration: null");
                return;
            }

            Type type = cfg.GetType();
            Console.WriteLine($"DownloadConfiguration: {type.FullName}");

            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                try
                {
                    object value = property.GetValue(cfg, null);
                    Console.WriteLine($"  {property.Name}: {value?.ToString() ?? "null"}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  {property.Name}: <nicht lesbar: {ex.Message}>");
                }
            }

            if (type.Name == "AlarmTextLibrariesDownload")
            {
                Console.WriteLine("  (DOWNLOAD) Unterschiedliche Alarm- und Textlisten erkannt:");

                PropertyInfo checkedProperty = type.GetProperty("Checked");
                if (checkedProperty != null)
                {
                    checkedProperty.SetValue(cfg, true, null);
                    Console.WriteLine("  (DOWNLOAD) Alarm- und Textlisten werden übernommen.");
                }
            }

            if (type.Name == "StartModules")
            {
                Console.WriteLine("  (DOWNLOAD) Module müssen nach dem Laden gestartet werden.");

                PropertyInfo actionProperty = type.GetProperty("Action");
                if (actionProperty != null)
                {
                    PropertyInfo noActionProperty = actionProperty.PropertyType.GetProperty("NoAction");
                    if (noActionProperty != null)
                        Console.WriteLine("  (DOWNLOAD) StartModules wird nicht auf NoAction gesetzt.");
                }
            }

            if (type.Name == "OverwriteTargetLanguages")
            {
                Console.WriteLine("  (DOWNLOAD) Unterschiedliche Zielsprachen erkannt.");

                PropertyInfo checkedProperty = type.GetProperty("Checked");
                if (checkedProperty != null)
                {
                    checkedProperty.SetValue(cfg, true, null);
                    Console.WriteLine("  (DOWNLOAD) Zielsprachen werden überschrieben.");
                }
            }
        }
    }

    static class Diagnostics
    {
        public static void ScanDeviceItem(DeviceItem item)
        {
            var softwareContainer = item.GetService<SoftwareContainer>();

            if (softwareContainer?.Software is PlcSoftware plcSoftware)
            {
                Console.WriteLine($"PLC Software: {plcSoftware.Name}");

                foreach (var block in plcSoftware.BlockGroup.Blocks)
                    Console.WriteLine($"Block: {block.Name}");

                ListTags(plcSoftware);
            }

            foreach (DeviceItem child in item.DeviceItems)
                ScanDeviceItem(child);
        }

        public static void ListTags(PlcSoftware plcSoftware)
        {
            foreach (var table in plcSoftware.TagTableGroup.TagTables)
            {
                Console.WriteLine($"Tag Table: {table.Name}");

                foreach (var tag in table.Tags)
                    Console.WriteLine($"{tag.Name} | {tag.DataTypeName}");
            }
        }
    }
}
