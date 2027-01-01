using System.Security.Cryptography;
using System.Text;
using CsvBatch.Core;

int passed = 0;
void Check(bool cond, string name)
{
    if (!cond) throw new Exception("FAIL: " + name);
    passed++; Console.WriteLine("PASS " + name);
}
void Eq(string a, string b, string name) => Check(a == b, name + $" (got [{a}] want [{b}])");

// parse + quoted newline/comma/quote, leading zeros
var rows = CsvCore.ParseCsv("a,b\r\n\"x,y\",\"he said \"\"hi\"\"\nline2\"\r\n00123,00789\n", ',');
Check(rows.Count == 3 && rows[1][0] == "x,y" && rows[1][1] == "he said \"hi\"\nline2" && rows[2][0] == "00123", "parse-quoted");

// decode BOM + windows-1252
string bom = CsvCore.DecodeCsvBytes(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("id,name\n1,x\n")).ToArray());
Eq(bom.Split('\n')[0], "id,name", "decode-bom");
var winBytes = new List<byte>(Encoding.UTF8.GetBytes("id,name\n1,caf")); winBytes.Add(0xE9); winBytes.Add(0x0A);
string win = CsvCore.DecodeCsvBytes(winBytes.ToArray());
Check(win.Contains("café"), "decode-windows1252-cafe");

// delimiter detection incl quoted semicolon not counted
Check(CsvCore.DetectDelimiter("a;b;c\n1;2;3") == ';', "detect-semicolon");
Check(CsvCore.DetectDelimiter("a\tb\tc\n1\t2\t3") == '\t', "detect-tab");
Check(CsvCore.DetectDelimiter("a,b\n\"x;y\",2") == ',', "detect-comma-quoted");

// merge union by header name, reordered columns, leading zeros preserved
var t1 = CsvCore.TableFromText("t1", "id,name,code\n00123,Widget,A-1\n00456,Gadget,B-2\n", ",");
var t2 = CsvCore.TableFromText("t2", "code,extra,id\nA-1,yes,00789\n", ",");
var union = CsvCore.MergeTables(new List<CsvTable> { t1, t2 }, "union");
Check(string.Join(",", union.Headers) == "id,name,code,extra", "merge-union-headers");
Check(union.Rows[0][0] == "00123" && union.Rows[0][3] == "", "merge-union-row0");
Check(union.Rows[2][0] == "00789" && union.Rows[2][2] == "A-1" && union.Rows[2][3] == "yes", "merge-union-row2-reorder");
var firstOnly = CsvCore.MergeTables(new List<CsvTable> { t1, t2 }, "first");
Check(string.Join(",", firstOnly.Headers) == "id,name,code", "merge-first-headers");

// clean: trim + empty + whole-row dedupe
var tc = CsvCore.TableFromText("t", "id,name\n00123, Widget \n00123,Widget\n\n00456,Gadget\n", ",");
var cleaned = CsvCore.BuildOutputs(new List<CsvTable> { tc }, new CsvOptions { MergeMode = "first", Trim = true, RemoveEmpty = true, DedupeMode = "row" });
Check(cleaned.MergedRows == 4 && cleaned.OutputRows == 2 && cleaned.RemovedEmpty == 1 && cleaned.RemovedDupes == 1, "clean-counts");
Check(cleaned.Parts[0].Rows[0][1] == "Widget" && cleaned.Parts[0].Rows[1][0] == "00456", "clean-values");

// columns dedupe + split
var ts = CsvCore.TableFromText("t", "id,name\n1,A\n1,B\n2,C\n3,D\n3,E\n", ",");
var colSplit = CsvCore.BuildOutputs(new List<CsvTable> { ts }, new CsvOptions { MergeMode = "first", Trim = false, RemoveEmpty = true, DedupeMode = "columns", DedupeColumns = new List<string> { "id" }, SplitSize = 2 });
Check(colSplit.RemovedDupes == 2 && colSplit.Parts.Count == 2 && colSplit.Parts[0].Rows.Count == 2 && colSplit.Parts[1].Rows[0][0] == "3", "columns-dedupe-split");
Check(string.Join(",", CsvCore.OutputFileNames(colSplit.Parts.Count, true)) == "csvbatch-part-001.csv,csvbatch-part-002.csv", "output-names-split");
Check(CsvCore.OutputFileNames(1, false)[0] == "csvbatch-output.csv", "output-name-single");

// serialize roundtrip with output delimiter ;
var serRows = new List<List<string>> { new() { "id", "note" }, new() { "1", "a;b" }, new() { "2", "say \"hi\"" }, new() { "3", "plain" } };
string ser = CsvCore.SerializeCsv(serRows, ';');
Check(ser.Contains("\"a;b\"") && ser.Contains("\"say \"\"hi\"\"\""), "serialize-escape");
var back = CsvCore.ParseCsv(ser, ';');
Check(back.Count == 4 && back[2][1] == "say \"hi\"", "serialize-roundtrip");

// sample files flow (same expectations as web sample)
var s1 = CsvCore.TableFromText("sample-a.csv", "id,name,code,qty\r\n00123,\"Widget, large\",A-1, 3 \r\n00123,\"Widget, large\",A-1,3\r\n\r\n00456,Gadget,B-2,5\r\n", "auto");
var s2 = CsvCore.TableFromText("sample-b.csv", "code,id,extra\r\nA-1,00789,yes\r\nB-2,00456,yes\r\n", "auto");
var sampleOut = CsvCore.BuildOutputs(new List<CsvTable> { s1, s2 }, new CsvOptions { Trim = true, RemoveEmpty = true, DedupeMode = "row", MergeMode = "union" });
Check(sampleOut.OutputRows == 4 && sampleOut.RemovedDupes == 1 && sampleOut.Headers.Contains("extra"), "sample-flow-dedupe-union"); // web UI default (no dedupe) yields 5; with row dedupe the exact duplicate is removed -> 4

// edge: empty file, header only, extra cells truncated, leading empty rows
var empty = CsvCore.TableFromText("e", "", "auto");
Check(empty.Headers.Count == 0 && empty.Rows.Count == 0, "edge-empty");
var headerOnly = CsvCore.TableFromText("h", "a,b,c\n", ",");
Check(headerOnly.Headers.Count == 3 && headerOnly.Rows.Count == 0, "edge-header-only");
var extra = CsvCore.TableFromText("x", "\n\na,b\n1,2,3,4\n5\n", ",");
Check(extra.LeadingEmpty == 2 && extra.TruncatedCells == 2 && extra.Rows[0].Count == 2 && extra.Rows[1][1] == "", "edge-truncate-leadingempty");

// dedupe key must not conflate ["a|b","c"] with ["a","b|c"] style collisions
var coll = new List<CsvTable> { CsvCore.TableFromText("c", "x,y\na\u001Fb,c\na,b\u001Fc\n", ",") };
var collOut = CsvCore.BuildOutputs(coll, new CsvOptions { MergeMode = "first", Trim = false, RemoveEmpty = false, DedupeMode = "row" });
Check(collOut.OutputRows == 2, "dedupe-no-key-collision");

// license: sign/verify/tamper/wrong product with a throwaway test keypair
using (var rsa = RSA.Create(2048))
{
    string priv = rsa.ToXmlString(true);
    string pub = rsa.ToXmlString(false);
    string payload = LicenseCore.MakePayload("Test Buyer|evil");
    Check(!payload.Contains("Test Buyer|"), "license-payload-sanitized");
    string key = LicenseCore.SignLicense(payload, priv);
    var ok = LicenseCore.VerifyLicense(key, pub);
    Check(ok.Valid && ok.Buyer == "Test Buyer/evil", "license-verify");
    var spaced = LicenseCore.VerifyLicense("  " + key + " \n", pub);
    Check(spaced.Valid, "license-verify-whitespace");
    string tamperedPayload = LicenseCore.Base64UrlEncode(Encoding.UTF8.GetBytes(payload.Replace("Test", "Haxx")));
    string tampered = tamperedPayload + "." + key.Split('.')[1];
    Check(!LicenseCore.VerifyLicense(tampered, pub).Valid, "license-tamper-rejected");
    string otherPayload = "OtherApp|1|PERPETUAL|Bob";
    string otherKey = LicenseCore.SignLicense(otherPayload, priv);
    Check(!LicenseCore.VerifyLicense(otherKey, pub).Valid, "license-wrong-product-rejected");
    Check(!LicenseCore.VerifyLicense("not-a-key", pub).Valid, "license-garbage-rejected");
}

// trial limit sanity for UI decisions
Check(LicenseCore.TrialRowLimit == 1000 && LicenseCore.PriceUsd == 4.99m, "trial-limit-price-constants");

Console.WriteLine($"ALL CORE TESTS PASSED: {passed} checks");
