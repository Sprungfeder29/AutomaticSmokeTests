using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace FirstPoc
{
    enum SignalType
    {
        Bool,
        Int16,
        Int32,
        Real,
        LReal
    }

    class SignalColumn
    {
        public string Name { get; }
        public SignalType Type { get; }

        public SignalColumn(string name, SignalType type)
        {
            Name = name;
            Type = type;
        }
    }

    class TimeSeriesRow
    {
        public double Time_s { get; set; }
        public Dictionary<string, double> Values { get; } =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    }

    class TimeSeries
    {
        public List<SignalColumn> Columns { get; } = new List<SignalColumn>();
        public List<TimeSeriesRow> Rows { get; } = new List<TimeSeriesRow>();

        public static TimeSeries LoadCsv(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("Zeitreihen-Datei nicht gefunden.", filePath);

            var series = new TimeSeries();
            var culture = CultureInfo.InvariantCulture;

            using (var reader = new StreamReader(filePath))
            {
                string headerLine = reader.ReadLine();
                if (headerLine == null)
                    throw new InvalidDataException("Die CSV-Datei ist leer.");

                string[] headers = headerLine.Split(';');

                for (int i = 1; i < headers.Length; i++)
                {
                    string[] parts = headers[i].Trim().Split(':');
                    if (parts.Length != 2)
                        throw new InvalidDataException(
                            $"Ungültige Kopfzeile '{headers[i]}'. Erwartet: TagName:Datentyp");

                    string name = parts[0].Trim();
                    SignalType type = ParseSignalType(parts[1].Trim());
                    series.Columns.Add(new SignalColumn(name, type));
                }

                if (series.Columns.Count == 0)
                    throw new InvalidDataException("Die CSV-Datei enthält keine Eingangssignale.");

                int lineNumber = 1;
                bool? timestampsWereNumeric = null;
                DateTimeOffset? firstTimestamp = null;

                while (!reader.EndOfStream)
                {
                    lineNumber++;
                    string line = reader.ReadLine();
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    string[] fields = line.Split(';');
                    if (fields.Length != headers.Length)
                        throw new InvalidDataException(
                            $"Zeile {lineNumber} hat {fields.Length} Spalten; erwartet: {headers.Length}.");

                    string timeText = fields[0].Trim();
                    double time_s;

                    if (double.TryParse(timeText, NumberStyles.Float, culture, out time_s))
                    {
                        if (timestampsWereNumeric == false)
                            throw new InvalidDataException(
                                $"Zeile {lineNumber}: Zeitwerte dürfen nicht zwischen Zahlen und Zeitstempeln wechseln.");

                        timestampsWereNumeric = true;
                    }
                    else if (DateTimeOffset.TryParse(
                        timeText,
                        culture,
                        DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal,
                        out DateTimeOffset timestamp))
                    {
                        if (timestampsWereNumeric == true)
                            throw new InvalidDataException(
                                $"Zeile {lineNumber}: Zeitwerte dürfen nicht zwischen Zahlen und Zeitstempeln wechseln.");

                        timestampsWereNumeric = false;
                        firstTimestamp = firstTimestamp ?? timestamp;
                        time_s = (timestamp - firstTimestamp.Value).TotalSeconds;
                    }
                    else
                    {
                        throw new InvalidDataException(
                            $"Ungültiger Zeitwert in Zeile {lineNumber}: '{fields[0]}'. Verwende Sekunden oder einen ISO-8601-Zeitstempel.");
                    }

                    var row = new TimeSeriesRow { Time_s = time_s };

                    for (int i = 0; i < series.Columns.Count; i++)
                    {
                        string text = fields[i + 1].Trim();
                        if (!double.TryParse(text, NumberStyles.Float,
                            culture, out double value))
                            throw new InvalidDataException(
                                $"Ungültiger Wert '{text}' in Zeile {lineNumber} für {series.Columns[i].Name}.");

                        if (series.Columns[i].Type == SignalType.Bool)
                        {
                            if (value != 0 && value != 1)
                                throw new InvalidDataException(
                                    $"Bool-Wert muss 0 oder 1 sein, gefunden: {value}");
                        }

                        row.Values[series.Columns[i].Name] = value;
                    }

                    series.Rows.Add(row);
                }
            }

            if (series.Rows.Count == 0)
                throw new InvalidDataException("Die CSV-Datei enthält keine Messzeilen.");

            series.Rows.Sort((left, right) => left.Time_s.CompareTo(right.Time_s));

            for (int i = 1; i < series.Rows.Count; i++)
            {
                if (series.Rows[i].Time_s < series.Rows[i - 1].Time_s)
                    throw new InvalidDataException("Die Zeitwerte müssen aufsteigend sortiert sein.");
            }

            return series;
        }

        public double Duration_s
        {
            get { return Rows.Count == 0 ? 0 : Rows[Rows.Count - 1].Time_s; }
        }

        private static SignalType ParseSignalType(string text)
        {
            switch (text.ToLowerInvariant())
            {
                case "bool": return SignalType.Bool;
                case "int16": return SignalType.Int16;
                case "int32": return SignalType.Int32;
                case "real": return SignalType.Real;
                case "lreal": return SignalType.LReal;
                default:
                    throw new InvalidDataException("Unbekannter Signaltyp: " + text);
            }
        }
    }

    class TimeSeriesRunner
    {
        private readonly PlcSimManager _sim;

        public TimeSeriesRunner(PlcSimManager sim)
        {
            _sim = sim;
        }

        public void RunStepped(
            TimeSeries input,
            IReadOnlyList<SignalColumn> outputs,
            string resultCsv,
            long cycleTime_ns)
        {
            if (input.Rows.Count == 0)
                throw new InvalidOperationException("Die Zeitreihe enthält keine Zeilen.");

            double duration_s = input.Duration_s;
            double cycle_s = cycleTime_ns / 1e9;

            if (cycle_s <= 0)
                throw new ArgumentOutOfRangeException(nameof(cycleTime_ns), "Die Zykluszeit muss größer als null sein.");

            int stepCount = Math.Max(1, (int)Math.Floor(duration_s / cycle_s) + 1);

            string resultDirectory = Path.GetDirectoryName(Path.GetFullPath(resultCsv));
            if (!string.IsNullOrEmpty(resultDirectory))
                Directory.CreateDirectory(resultDirectory);

            _sim.EnterSteppedMode(cycleTime_ns);

            try
            {
                using (var writer = new StreamWriter(resultCsv, false))
                {
                    writer.Write("t");
                    foreach (SignalColumn output in outputs)
                        writer.Write(";" + output.Name + ":" + GetTypeName(output.Type));
                    writer.WriteLine();

                    int inputRowIndex = 0;
                    TimeSeriesRow activeRow = input.Rows[0];

                    for (int step = 0; step < stepCount; step++)
                    {
                        double virtualTime_s = step * cycle_s;

                        while (inputRowIndex + 1 < input.Rows.Count &&
                               input.Rows[inputRowIndex + 1].Time_s <= virtualTime_s)
                        {
                            inputRowIndex++;
                        }

                        activeRow = input.Rows[inputRowIndex];

                        foreach (SignalColumn column in input.Columns)
                            _sim.WriteValue(column.Name, column.Type,
                                activeRow.Values[column.Name]);

                        _sim.Step();

                        writer.Write(virtualTime_s.ToString("0.0###", CultureInfo.InvariantCulture));

                        foreach (SignalColumn output in outputs)
                        {
                            double value = _sim.ReadValue(output.Name, output.Type);
                            writer.Write(";" + value.ToString("0.################", CultureInfo.InvariantCulture));
                        }

                        writer.WriteLine();
                    }

                    writer.Flush();
                }

                Console.WriteLine($"Zeitreihe fertig: {stepCount} Schritte.");
                Console.WriteLine($"Virtuelle Zeit: {_sim.PlcTime_s:0.###} s");
                Console.WriteLine($"Ausgabe: {resultCsv}");
            }
            finally
            {
                _sim.ExitSteppedMode();
            }
        }

        public void RunRealTime(
            TimeSeries input,
            IReadOnlyList<SignalColumn> outputs,
            string resultCsv,
            int pollInterval_ms)
        {
            if (input.Rows.Count == 0)
                throw new InvalidOperationException("Die Zeitreihe enthält keine Zeilen.");

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            int inputRowIndex = 0;

            string resultDirectory = Path.GetDirectoryName(Path.GetFullPath(resultCsv));
            if (!string.IsNullOrEmpty(resultDirectory))
                Directory.CreateDirectory(resultDirectory);

            using (var writer = new StreamWriter(resultCsv, false))
            {
                writer.Write("t");
                foreach (SignalColumn output in outputs)
                    writer.Write(";" + output.Name + ":" + GetTypeName(output.Type));
                writer.WriteLine();

                while (true)
                {
                    double elapsed_s = stopwatch.Elapsed.TotalSeconds;

                    while (inputRowIndex + 1 < input.Rows.Count &&
                           input.Rows[inputRowIndex + 1].Time_s <= elapsed_s)
                    {
                        inputRowIndex++;
                    }

                    TimeSeriesRow activeRow = input.Rows[inputRowIndex];

                    foreach (SignalColumn column in input.Columns)
                    {
                        _sim.WriteValue(column.Name, column.Type,
                            activeRow.Values[column.Name]);
                    }

                    writer.Write(elapsed_s.ToString("0.0###", CultureInfo.InvariantCulture));

                    foreach (SignalColumn output in outputs)
                    {
                        double value = _sim.ReadValue(output.Name, output.Type);
                        writer.Write(";" + value.ToString("0.################", CultureInfo.InvariantCulture));
                    }

                    writer.WriteLine();

                    if (elapsed_s >= input.Duration_s)
                        break;

                    Thread.Sleep(pollInterval_ms);
                }
            }

            stopwatch.Stop();
            Console.WriteLine($"RealTime-Zeitreihe fertig. Ausgabe: {resultCsv}");

            string plotHtml = Path.ChangeExtension(resultCsv, null) + "_plot.html";
            PlotlyPlotter.WriteHtml(input, outputs, resultCsv, plotHtml);
        }

        private static string GetTypeName(SignalType type)
        {
            switch (type)
            {
                case SignalType.Bool: return "Bool";
                case SignalType.Int16: return "Int16";
                case SignalType.Int32: return "Int32";
                case SignalType.Real: return "Real";
                case SignalType.LReal: return "LReal";
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }
    }
}
