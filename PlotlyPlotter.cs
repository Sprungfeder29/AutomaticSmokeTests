using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FirstPoc
{
    static class PlotlyPlotter
    {
        public static void WriteHtml(TimeSeries input, IReadOnlyList<SignalColumn> outputs,
            string resultCsv, string htmlPath)
        {
            if (!File.Exists(resultCsv))
                throw new FileNotFoundException("Ergebnis-CSV nicht gefunden.", resultCsv);

            var result = ReadResult(resultCsv);
            var inputData = BuildHeldInputData(input, result.Time);

            string directory = Path.GetDirectoryName(Path.GetFullPath(htmlPath));
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var script = new StringBuilder();
            script.Append("<!DOCTYPE html>");
            script.Append("<html lang=\"de\"><head><meta charset=\"utf-8\">");
            script.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            script.Append("<title>Zeitreihen-Simulation</title>");
            script.Append("<script src=\"https://cdn.plot.ly/plotly-2.35.2.min.js\"></script>");
            script.Append("<style>html,body,#plot{width:100%;height:100%;margin:0;font-family:Segoe UI,Arial,sans-serif;}body{background:#f4f6f8;}#plot{min-height:760px;}</style>");
            script.Append("</head><body><div id=\"plot\"></div><script>");

            var traceCount = 0;
            script.Append("const traces=[];");

            foreach (SignalColumn column in input.Columns)
            {
                AppendTrace(script, column.Name, result.Time,
                    inputData[column.Name], 1, traceCount++);
            }

            foreach (SignalColumn column in outputs)
            {
                AppendTrace(script, column.Name, result.Time,
                    result.Values[column.Name], 2, traceCount++);
            }

            script.Append("const inputNames=" + JavaScriptStringArray(input.Columns) + ";");
            script.Append("const outputNames=" + JavaScriptStringArray(outputs) + ";");

            script.Append("const inputStart=0,inputEnd=" + input.Columns.Count + ";");
            script.Append("const outputStart=" + input.Columns.Count + ",outputEnd=" + traceCount + ";");

            script.Append("function dropdownButtons(start,end,names,label){");
            script.Append("const buttons=[{label:'Alle '+label,method:'update',args:[{visible:traces.map((_,t)=>t>=start&&t<end?true:(traces[t].visible===undefined?true:traces[t].visible))}] }];");
            script.Append("for(let i=0;i<names.length;i++){buttons.push({label:names[i],method:'update',args:[{visible:traces.map((_,t)=>t>=start&&t<end?(t===start+i):(traces[t].visible===undefined?true:traces[t].visible))}]})}");
            script.Append("buttons.push({label:'Ausblenden',method:'update',args:[{visible:traces.map((_,t)=>t>=start&&t<end?false:(traces[t].visible===undefined?true:traces[t].visible))}]});");
            script.Append("return buttons;");
            script.Append("}");

            script.Append("const layout={height:760,margin:{l:70,r:30,t:110,b:55},hovermode:'x unified',showlegend:true,legend:{orientation:'h',x:0,y:1.15},grid:{rows:2,columns:1,pattern:'independent',roworder:'top to bottom'},title:{text:'PLC-Zeitreihe',x:0.02},xaxis:{title:'Virtuelle Zeit [s]',rangeslider:{visible:false},matches:'x'},xaxis2:{title:'Virtuelle Zeit [s]',matches:'x'},yaxis:{title:'Inputs'},yaxis2:{title:'Outputs'},updatemenus:[{type:'dropdown',direction:'down',showactive:true,x:0,xanchor:'left',y:1.07,yanchor:'top',pad:{r:8,t:8},buttons:dropdownButtons(inputStart,inputEnd,inputNames,'Inputs')},{type:'dropdown',direction:'down',showactive:true,x:0.24,xanchor:'left',y:1.07,yanchor:'top',pad:{r:8,t:8},buttons:dropdownButtons(outputStart,outputEnd,outputNames,'Outputs')}],dragmode:'zoom'};");

            script.Append("Plotly.newPlot('plot',traces,layout,{responsive:true,displaylogo:false,modeBarButtonsToRemove:['lasso2d','select2d']});");
            script.Append("</script></body></html>");

            File.WriteAllText(htmlPath, script.ToString(), Encoding.UTF8);

            Console.WriteLine("Plot: " + htmlPath);
            OpenBrowser(htmlPath);
        }

        private static void AppendTrace(StringBuilder script, string name, List<double> x,
            List<double> y, int row, int traceIndex)
        {
            script.Append("traces.push({name:" + JavaScriptString(name));
            script.Append(",x:" + JavaScriptNumberArray(x));
            script.Append(",y:" + JavaScriptNumberArray(y));
            script.Append(",type:'scatter',mode:'lines',line:{width:2},hovertemplate:'%{x:.6g} s<br>%{y:.6g}<extra>" +
                JavaScriptExtraName(name) + "</extra>',xaxis:'x" + (row == 1 ? "" : "2") + "',yaxis:'y" + (row == 1 ? "" : "2") + "'});");
        }

        private static ResultData ReadResult(string resultCsv)
        {
            var data = new ResultData();
            using (var reader = new StreamReader(resultCsv))
            {
                string header = reader.ReadLine();
                if (header == null)
                    throw new InvalidDataException("Die Ergebnis-CSV ist leer.");

                string[] headers = header.Split(';');
                for (int i = 1; i < headers.Length; i++)
                    data.Values[headers[i].Split(':')[0]] = new List<double>();

                var culture = CultureInfo.InvariantCulture;
                while (!reader.EndOfStream)
                {
                    string line = reader.ReadLine();
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    string[] fields = line.Split(';');
                    if (!double.TryParse(fields[0], NumberStyles.Float, culture, out double time))
                        continue;

                    data.Time.Add(time);
                    for (int i = 1; i < fields.Length && i < headers.Length; i++)
                    {
                        if (double.TryParse(fields[i], NumberStyles.Float, culture, out double value))
                            data.Values[headers[i].Split(':')[0]].Add(value);
                    }
                }
            }

            return data;
        }

        private static Dictionary<string, List<double>> BuildHeldInputData(TimeSeries input, List<double> time)
        {
            var values = new Dictionary<string, List<double>>(StringComparer.OrdinalIgnoreCase);
            foreach (SignalColumn column in input.Columns)
                values[column.Name] = new List<double>();

            int rowIndex = 0;
            foreach (double currentTime in time)
            {
                while (rowIndex + 1 < input.Rows.Count &&
                       input.Rows[rowIndex + 1].Time_s <= currentTime)
                {
                    rowIndex++;
                }

                foreach (SignalColumn column in input.Columns)
                    values[column.Name].Add(input.Rows[rowIndex].Values[column.Name]);
            }

            return values;
        }

        private static string JavaScriptStringArray(IReadOnlyList<SignalColumn> columns)
        {
            var names = new List<string>();
            foreach (SignalColumn column in columns)
                names.Add(column.Name);

            return JavaScriptStringArray(names);
        }

        private static string JavaScriptStringArray(IEnumerable<string> values)
        {
            var items = new List<string>();
            foreach (string value in values)
                items.Add(JavaScriptString(value));
            return "[" + string.Join(",", items) + "]";
        }

        private static string JavaScriptNumberArray(IReadOnlyList<double> values)
        {
            var items = new List<string>();
            foreach (double value in values)
                items.Add(value.ToString("R", CultureInfo.InvariantCulture));
            return "[" + string.Join(",", items) + "]";
        }

        private static string JavaScriptString(string value)
        {
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"")
                .Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
        }

        private static string JavaScriptExtraName(string value)
        {
            return value.Replace("<", "&lt;").Replace(">", "&gt;");
        }

        private static void OpenBrowser(string htmlPath)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = htmlPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Plot konnte nicht automatisch geöffnet werden: " + ex.Message);
                Console.WriteLine("Datei: " + htmlPath);
            }
        }

        private sealed class ResultData
        {
            public List<double> Time { get; } = new List<double>();
            public Dictionary<string, List<double>> Values { get; } =
                new Dictionary<string, List<double>>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
