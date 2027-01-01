using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CsvBatch.Core
{
    public sealed class CsvTable
    {
        public string Name { get; set; } = "";
        public List<string> Headers { get; set; } = new();
        public List<List<string>> Rows { get; set; } = new();
        public char Delimiter { get; set; } = ',';
        public int LeadingEmpty { get; set; }
        public int TruncatedCells { get; set; }
    }

    public sealed class CsvOptions
    {
        public string MergeMode { get; set; } = "union";      // union | first
        public string DedupeMode { get; set; } = "none";      // none | row | columns
        public List<string> DedupeColumns { get; set; } = new();
        public bool Trim { get; set; } = true;
        public bool RemoveEmpty { get; set; } = true;
        public int SplitSize { get; set; } = 0;
        public char OutputDelimiter { get; set; } = ',';
        public string InputDelimiter { get; set; } = "auto";  // auto | , ; \t |
    }

    public sealed class CsvResult
    {
        public List<string> Headers { get; set; } = new();
        public List<CsvTable> Parts { get; set; } = new();
        public int MergedRows { get; set; }
        public int RemovedEmpty { get; set; }
        public int RemovedDupes { get; set; }
        public int OutputRows { get; set; }
    }

    public static class CsvCore
    {
        private static readonly char[] Candidates = { ',', ';', '\t', '|' };

        // Windows-1252 codepoints for bytes 0x80-0x9F (undefined slots map to same codepoint).
        private static readonly int[] Cp1252High =
        {
            0x20AC,0x0081,0x201A,0x0192,0x201E,0x2026,0x2020,0x2021,
            0x02C6,0x2030,0x0160,0x2039,0x0152,0x008D,0x017D,0x008F,
            0x0090,0x2018,0x2019,0x201C,0x201D,0x2022,0x2013,0x2014,
            0x02DC,0x2122,0x0161,0x203A,0x0153,0x009D,0x017E,0x0178
        };

        public static string StripBom(string text)
        {
            if (!string.IsNullOrEmpty(text) && text[0] == '\uFEFF') return text.Substring(1);
            return text ?? "";
        }

        public static string DecodeCsvBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            int offset = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) offset = 3;
            byte[] body;
            if (offset == 0) body = bytes;
            else { body = new byte[bytes.Length - offset]; Array.Copy(bytes, offset, body, 0, body.Length); }
            try
            {
                return StripBom(new UTF8Encoding(false, true).GetString(body));
            }
            catch (DecoderFallbackException)
            {
                var sb = new StringBuilder(body.Length);
                foreach (byte b in body)
                {
                    if (b >= 0x80 && b <= 0x9F) sb.Append((char)Cp1252High[b - 0x80]);
                    else sb.Append((char)b);
                }
                return StripBom(sb.ToString());
            }
        }

        public static char DetectDelimiter(string text)
        {
            var counts = new Dictionary<char, int> { [','] = 0, [';'] = 0, ['\t'] = 0, ['|'] = 0 };
            string src = StripBom(text ?? "");
            bool inQuotes = false;
            for (int i = 0; i < src.Length; i++)
            {
                char ch = src[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < src.Length && src[i + 1] == '"') i++;
                        else inQuotes = false;
                    }
                    continue;
                }
                if (ch == '"') { inQuotes = true; continue; }
                if (ch == '\n' || ch == '\r') break;
                if (counts.ContainsKey(ch)) counts[ch]++;
            }
            char best = ','; int bestCount = -1;
            foreach (char c in Candidates)
            {
                if (counts[c] > bestCount) { bestCount = counts[c]; best = c; }
            }
            return best;
        }

        public static List<List<string>> ParseCsv(string text, char delimiter)
        {
            string src = StripBom(text ?? "");
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool inQuotes = false;

            void EndCell() { row.Add(cell.ToString()); cell.Clear(); }
            void EndRow() { EndCell(); rows.Add(new List<string>(row)); row.Clear(); }

            for (int i = 0; i < src.Length; i++)
            {
                char ch = src[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < src.Length && src[i + 1] == '"') { cell.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else cell.Append(ch);
                    continue;
                }
                if (ch == '"' && cell.Length == 0) { inQuotes = true; continue; }
                if (ch == delimiter) { EndCell(); continue; }
                if (ch == '\r')
                {
                    if (i + 1 < src.Length && src[i + 1] == '\n') i++;
                    EndRow(); continue;
                }
                if (ch == '\n') { EndRow(); continue; }
                cell.Append(ch);
            }
            if (cell.Length > 0 || row.Count > 0) EndRow();
            return rows;
        }

        public static string SerializeCsv(IEnumerable<List<string>> rows, char delimiter)
        {
            string Esc(string? v)
            {
                string s = v ?? "";
                if (s.IndexOf(delimiter) >= 0 || s.IndexOf('"') >= 0 || s.IndexOf('\n') >= 0 || s.IndexOf('\r') >= 0)
                    return "\"" + s.Replace("\"", "\"\"") + "\"";
                return s;
            }
            var lines = rows.Select(r => string.Join(delimiter.ToString(), r.Select(Esc)));
            string joined = string.Join("\r\n", lines);
            return rows.Any() ? joined + "\r\n" : "";
        }

        public static bool IsEmptyRow(IEnumerable<string>? row)
        {
            if (row == null) return true;
            foreach (string c in row) if (!string.IsNullOrWhiteSpace(c)) return false;
            return true;
        }

        public static CsvTable TableFromText(string name, string text, string? delimiterOpt)
        {
            char delim = (string.IsNullOrEmpty(delimiterOpt) || delimiterOpt == "auto")
                ? DetectDelimiter(text)
                : delimiterOpt == "\\t" ? '\t' : delimiterOpt[0];
            var all = ParseCsv(text, delim);
            int start = 0;
            while (start < all.Count && IsEmptyRow(all[start])) start++;
            var table = new CsvTable { Name = name ?? "", Delimiter = delim, LeadingEmpty = start };
            if (start >= all.Count)
            {
                table.Headers = new List<string>();
                table.Rows = new List<List<string>>();
                return table;
            }
            var headers = all[start].Select(h => (h ?? "").Trim()).ToList();
            table.Headers = headers;
            int truncated = 0;
            var rows = new List<List<string>>();
            for (int i = start + 1; i < all.Count; i++)
            {
                var r = new List<string>(all[i]);
                if (r.Count > headers.Count) { truncated += r.Count - headers.Count; r = r.GetRange(0, headers.Count); }
                while (r.Count < headers.Count) r.Add("");
                rows.Add(r.Select(c => c ?? "").ToList());
            }
            table.Rows = rows;
            table.TruncatedCells = truncated;
            return table;
        }

        public static (List<string> Headers, List<List<string>> Rows) MergeTables(IList<CsvTable> tables, string? mode)
        {
            var valid = (tables ?? new List<CsvTable>()).Where(t => t != null && t.Headers != null && t.Headers.Count > 0).ToList();
            if (valid.Count == 0) return (new List<string>(), new List<List<string>>());
            List<string> headers;
            if (mode == "first") headers = new List<string>(valid[0].Headers);
            else
            {
                headers = new List<string>();
                foreach (var t in valid) foreach (string h in t.Headers) if (!headers.Contains(h)) headers.Add(h);
            }
            var rows = new List<List<string>>();
            foreach (var t in valid)
            {
                var idx = headers.Select(h => t.Headers.IndexOf(h)).ToList();
                foreach (var r in t.Rows)
                {
                    rows.Add(idx.Select(j => j == -1 || j >= r.Count ? "" : (r[j] ?? "")).ToList());
                }
            }
            return (headers, rows);
        }

        public static (List<string> Headers, List<List<string>> Rows, int RemovedEmpty, int RemovedDupes) CleanTable(
            IList<string> headers, IList<List<string>> rows, CsvOptions opts)
        {
            var outRows = new List<List<string>>();
            foreach (var r in rows ?? new List<List<string>>())
            {
                var row = new List<string>();
                for (int j = 0; j < headers.Count; j++)
                {
                    string v = j < r.Count ? (r[j] ?? "") : "";
                    if (opts.Trim) v = v.Trim();
                    row.Add(v);
                }
                outRows.Add(row);
            }
            int removedEmpty = 0;
            if (opts.RemoveEmpty)
            {
                var kept = new List<List<string>>();
                foreach (var r in outRows) { if (IsEmptyRow(r)) removedEmpty++; else kept.Add(r); }
                outRows = kept;
            }
            int removedDupes = 0;
            if (opts.DedupeMode == "row" || opts.DedupeMode == "columns")
            {
                List<int>? colIdx = null;
                if (opts.DedupeMode == "columns")
                    colIdx = (opts.DedupeColumns ?? new List<string>()).Select(n => ((IList<string>)headers).IndexOf(n)).Where(j => j != -1).ToList();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var kept = new List<List<string>>();
                foreach (var r in outRows)
                {
                    var keyCells = colIdx != null ? colIdx.Select(j => r[j]) : r;
                    string key = string.Concat(keyCells.Select(c => c.Length + ":" + c + ";"));
                    if (!seen.Add(key)) { removedDupes++; continue; }
                    kept.Add(r);
                }
                outRows = kept;
            }
            return (new List<string>(headers), outRows, removedEmpty, removedDupes);
        }

        public static List<CsvTable> SplitTable(IList<string> headers, IList<List<string>> rows, int chunkSize)
        {
            if (chunkSize <= 0 || rows.Count <= chunkSize)
                return new List<CsvTable> { new CsvTable { Headers = new List<string>(headers), Rows = new List<List<string>>(rows) } };
            var parts = new List<CsvTable>();
            for (int i = 0; i < rows.Count; i += chunkSize)
            {
                var slice = new List<List<string>>();
                for (int j = i; j < Math.Min(i + chunkSize, rows.Count); j++) slice.Add(rows[j]);
                parts.Add(new CsvTable { Headers = new List<string>(headers), Rows = slice });
            }
            return parts;
        }

        public static CsvResult BuildOutputs(IList<CsvTable> tables, CsvOptions opts)
        {
            opts ??= new CsvOptions();
            var merged = MergeTables(tables, opts.MergeMode);
            var cleaned = CleanTable(merged.Headers, merged.Rows, opts);
            var parts = SplitTable(cleaned.Headers, cleaned.Rows, opts.SplitSize);
            return new CsvResult
            {
                Headers = cleaned.Headers,
                Parts = parts,
                MergedRows = merged.Rows.Count,
                RemovedEmpty = cleaned.RemovedEmpty,
                RemovedDupes = cleaned.RemovedDupes,
                OutputRows = cleaned.Rows.Count
            };
        }

        public static List<string> OutputFileNames(int count, bool split)
        {
            var names = new List<string>();
            for (int i = 0; i < count; i++)
            {
                if (split && count > 1) names.Add($"csvbatch-part-{i + 1:D3}.csv");
                else names.Add("csvbatch-output.csv");
            }
            return names;
        }
    }
}
