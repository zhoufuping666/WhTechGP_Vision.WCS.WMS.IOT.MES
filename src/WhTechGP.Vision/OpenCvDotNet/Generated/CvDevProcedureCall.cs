// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: execution context for a CvDev procedure plus a small
// CvDev subset interpreter (assignments, arithmetic, if/for/while and common
// operators). Unsupported statements raise CvDevEngineException with a clear message.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvDevProcedureCall
    {
        private System.IntPtr call;
        private OpenCvDotNet.CvDevProcedure procedure;
        private bool initialized;

        private readonly Dictionary<int, CvTuple> _ctrlByIndex = new Dictionary<int, CvTuple>();
        private readonly Dictionary<string, CvTuple> _ctrlByName = new Dictionary<string, CvTuple>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, CvObject> _iconicByIndex = new Dictionary<int, CvObject>();
        private readonly Dictionary<string, CvObject> _iconicByName = new Dictionary<string, CvObject>(StringComparer.OrdinalIgnoreCase);

        internal CvDevProcedureCall(System.String procedureName)
        {
            procedure = new CvDevProcedure(procedureName);
            call = CvCompatUtil.NewHandle();
            initialized = true;
        }

        public CvDevProcedureCall(OpenCvDotNet.CvDevProcedure procedure)
        {
            this.procedure = procedure;
            call = CvCompatUtil.NewHandle();
            initialized = procedure != null && procedure.IsInitialized();
        }

        public void Dispose()
        {
            initialized = false;
            call = IntPtr.Zero;
        }

        public void Execute()
        {
            if (!initialized || procedure == null || procedure.Definition == null)
                throw new CvDevEngineException("CvDevProcedureCall is not initialized.");

            CvDevExecContext context = new CvDevExecContext();

            // Bind iconic inputs by position and by name.
            CvDevProcedureDef def = procedure.Definition;
            for (int i = 0; i < def.IconicInputs.Count; i++)
            {
                CvObject obj;
                if (_iconicByName.TryGetValue(def.IconicInputs[i], out obj))
                    context.SetIconic(def.IconicInputs[i], obj);
                else if (_iconicByIndex.TryGetValue(i, out obj))
                    context.SetIconic(def.IconicInputs[i], obj);
            }
            foreach (var kv in _iconicByName) context.SetIconic(kv.Key, kv.Value);

            // Bind control inputs by name and by index.
            for (int i = 0; i < def.CtrlInputs.Count; i++)
            {
                CvTuple t;
                if (_ctrlByName.TryGetValue(def.CtrlInputs[i], out t))
                    context.SetCtrl(def.CtrlInputs[i], t);
                else if (_ctrlByIndex.TryGetValue(i, out t))
                    context.SetCtrl(def.CtrlInputs[i], t);
            }
            foreach (var kv in _ctrlByName) context.SetCtrl(kv.Key, kv.Value);

            CvDevInterpreter interpreter = new CvDevInterpreter(context);
            interpreter.Run(def.Body);

            // Copy procedure outputs back to the call object.
            _ctrlByName.Clear();
            _ctrlByIndex.Clear();
            _iconicByName.Clear();
            _iconicByIndex.Clear();
            for (int i = 0; i < def.CtrlOutputs.Count; i++)
            {
                CvTuple t;
                if (context.TryGetCtrl(def.CtrlOutputs[i], out t))
                {
                    _ctrlByName[def.CtrlOutputs[i]] = t;
                    _ctrlByIndex[i] = t;
                }
            }
            for (int i = 0; i < def.IconicOutputs.Count; i++)
            {
                CvObject o;
                if (context.TryGetIconic(def.IconicOutputs[i], out o))
                {
                    _iconicByName[def.IconicOutputs[i]] = o;
                    _iconicByIndex[i] = o;
                }
            }
        }

        public System.Boolean IsInitialized()
        {
            return initialized && call != IntPtr.Zero;
        }

        public void Reset()
        {
            _ctrlByName.Clear();
            _ctrlByIndex.Clear();
            _iconicByName.Clear();
            _iconicByIndex.Clear();
        }

        public CvTuple GetOutputCtrlParamTuple(System.Int32 index)
        {
            CvTuple t;
            return _ctrlByIndex.TryGetValue(index, out t) ? t : new CvTuple();
        }

        public CvTuple GetOutputCtrlParamTuple(System.String name)
        {
            CvTuple t;
            return name != null && _ctrlByName.TryGetValue(name, out t) ? t : new CvTuple();
        }

        public CvImage GetOutputIconicParamImage(System.Int32 index)
        {
            return AsImage(GetOutputIconicParamObject(index));
        }

        public CvImage GetOutputIconicParamImage(System.String name)
        {
            return AsImage(GetOutputIconicParamObject(name));
        }

        public CvObject GetOutputIconicParamObject(System.Int32 index)
        {
            CvObject o;
            return _iconicByIndex.TryGetValue(index, out o) ? o : null;
        }

        public CvObject GetOutputIconicParamObject(System.String name)
        {
            CvObject o;
            return name != null && _iconicByName.TryGetValue(name, out o) ? o : null;
        }

        public CvRegion GetOutputIconicParamRegion(System.Int32 index)
        {
            CvObject o = GetOutputIconicParamObject(index);
            return o == null ? null : o as CvRegion ?? new CvRegion(o);
        }

        public CvRegion GetOutputIconicParamRegion(System.String name)
        {
            CvObject o = GetOutputIconicParamObject(name);
            return o == null ? null : o as CvRegion ?? new CvRegion(o);
        }

        public CvXLD GetOutputIconicParamXld(System.Int32 index)
        {
            CvObject o = GetOutputIconicParamObject(index);
            return o == null ? null : o as CvXLD;
        }

        public CvXLD GetOutputIconicParamXld(System.String name)
        {
            CvObject o = GetOutputIconicParamObject(name);
            return o == null ? null : o as CvXLD;
        }

        public void SetInputCtrlParamTuple(System.Int32 index, CvTuple tuple)
        {
            _ctrlByIndex[index] = tuple;
        }

        public void SetInputCtrlParamTuple(System.String name, CvTuple tuple)
        {
            if (name != null) _ctrlByName[name] = tuple;
        }

        public void SetInputIconicParamObject(System.Int32 index, CvObject iconic)
        {
            _iconicByIndex[index] = iconic;
        }

        public void SetInputIconicParamObject(System.String name, CvObject iconic)
        {
            if (name != null) _iconicByName[name] = iconic;
        }

        private static CvImage AsImage(CvObject obj)
        {
            if (obj == null) return null;
            return obj as CvImage ?? new CvImage(obj);
        }
    }

    #region Interpreter

    internal sealed class CvDevExecContext
    {
        internal readonly Dictionary<string, CvTuple> Ctrl = new Dictionary<string, CvTuple>(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, CvObject> Iconic = new Dictionary<string, CvObject>(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, CvHandle> Handles = new Dictionary<string, CvHandle>(StringComparer.OrdinalIgnoreCase);

        internal void SetCtrl(string name, CvTuple value) { Ctrl[name] = value; }
        internal void SetIconic(string name, CvObject value) { Iconic[name] = value; }
        internal bool TryGetCtrl(string name, out CvTuple v) { return Ctrl.TryGetValue(name, out v); }
        internal bool TryGetIconic(string name, out CvObject v) { return Iconic.TryGetValue(name, out v); }
    }

    internal sealed class CvDevInterpreter
    {
        private readonly CvDevExecContext ctx;
        private int lineNumber;
        private string currentLine;

        internal CvDevInterpreter(CvDevExecContext context) { ctx = context; }

        internal void Run(List<string> lines)
        {
            int i = 0;
            RunBlock(lines, ref i);
        }

        private CvDevEngineException Error(string message)
        {
            return new CvDevEngineException(message, 0, "CvDevProcedure", "", lineNumber, currentLine ?? "");
        }

        private void RunBlock(List<string> lines, ref int i)
        {
            while (i < lines.Count)
            {
                currentLine = lines[i];
                lineNumber = i + 1;
                string line = (currentLine ?? "").Trim();
                i++;
                if (line.Length == 0 || line.StartsWith("*")) continue;
                string lower = line.ToLowerInvariant();

                if (lower.StartsWith("endif")) return;
                if (lower.StartsWith("endfor")) return;
                if (lower.StartsWith("endwhile")) return;
                if (lower.StartsWith("else")) return;
                if (line.StartsWith("elsif", StringComparison.OrdinalIgnoreCase))
                    throw Error("'elsif' is not supported by the lightweight CvDev interpreter; use nested 'if' instead.");

                if (lower.StartsWith("if "))
                {
                    string expr = line.Substring(3).Trim();
                    if (!expr.StartsWith("(") || !expr.EndsWith(")"))
                        throw Error("Malformed 'if' statement: " + line);
                    bool condition = ToBool(Eval(expr.Substring(1, expr.Length - 2)));
                    if (condition)
                    {
                        RunBlock(lines, ref i);
                        // Consume any else branch and the closing endif.
                        while (i < lines.Count)
                        {
                            string t = (lines[i] ?? "").Trim().ToLowerInvariant();
                            if (t.StartsWith("endif")) { i++; break; }
                            if (t.StartsWith("else")) { i++; RunBlock(lines, ref i); continue; }
                            if (t.StartsWith("elsif")) throw Error("'elsif' is not supported.");
                            break;
                        }
                    }
                    else
                    {
                        // Skip the true branch up to else/endif.
                        SkipBranch(lines, ref i);
                        if (i < lines.Count && (lines[i] ?? "").Trim().StartsWith("else", StringComparison.OrdinalIgnoreCase))
                        {
                            i++;
                            RunBlock(lines, ref i);
                            while (i < lines.Count && !(lines[i] ?? "").Trim().StartsWith("endif", StringComparison.OrdinalIgnoreCase)) i++;
                            if (i < lines.Count) i++;
                        }
                    }
                    continue;
                }

                Match forMatch = Regex.Match(line,
                    @"^for\s+([A-Za-z_]\w*)\s*:=\s*(.+?)\s+to\s+(.+?)(?:\s+by\s+(.+?))?$",
                    RegexOptions.IgnoreCase);
                if (forMatch.Success)
                {
                    string var = forMatch.Groups[1].Value;
                    double start = ToDouble(Eval(forMatch.Groups[2].Value));
                    double end = ToDouble(Eval(forMatch.Groups[3].Value));
                    double step = forMatch.Groups[4].Success ? ToDouble(Eval(forMatch.Groups[4].Value)) : 1;
                    if (Math.Abs(step) < 1e-12) throw Error("'for' step must not be zero.");
                    int startIndex = i;
                    int endIndex = FindBlockEnd(lines, startIndex);
                    List<string> body = lines.GetRange(startIndex, Math.Max(0, endIndex - startIndex));
                    i = endIndex + 1;
                    for (double v = start; step > 0 ? v <= end : v >= end; v += step)
                    {
                        ctx.SetCtrl(var, new CvTuple(v));
                        int bi = 0;
                        RunBlock(body, ref bi);
                    }
                    continue;
                }

                if (lower.StartsWith("while "))
                {
                    string expr = line.Substring(6).Trim();
                    if (expr.StartsWith("(") && expr.EndsWith(")")) expr = expr.Substring(1, expr.Length - 2);
                    int startIndex = i;
                    int endIndex = FindBlockEnd(lines, startIndex);
                    List<string> body = lines.GetRange(startIndex, Math.Max(0, endIndex - startIndex));
                    i = endIndex + 1;
                    int guard = 0;
                    while (ToBool(Eval(expr)))
                    {
                        int bi = 0;
                        RunBlock(body, ref bi);
                        if (++guard > 1000000) throw Error("'while' loop exceeded the safety limit.");
                    }
                    continue;
                }

                int assign = FindTopLevelAssign(line);
                if (assign > 0)
                {
                    string name = line.Substring(0, assign).Trim();
                    string expr = line.Substring(assign + 1).Trim();
                    if (!IsIdentifier(name)) throw Error("Invalid assignment target: " + name);
                    ctx.SetCtrl(name, ToTuple(Eval(expr)));
                    continue;
                }

                int paren = line.IndexOf('(');
                if (paren > 0 && line.TrimEnd().EndsWith(")"))
                {
                    string opName = line.Substring(0, paren).Trim();
                    string argText = line.Substring(paren + 1, line.TrimEnd().Length - paren - 2);
                    List<string> args = SplitArgs(argText);
                    ExecuteOperator(opName.ToLowerInvariant(), args);
                    continue;
                }

                throw Error("Unsupported CvDev statement: " + line);
            }
        }

        private void SkipBranch(List<string> lines, ref int i)
        {
            int depth = 0;
            while (i < lines.Count)
            {
                string t = (lines[i] ?? "").Trim().ToLowerInvariant();
                if (t.StartsWith("if ")) depth++;
                else if (t.StartsWith("endif"))
                {
                    if (depth == 0) { i++; return; }
                    depth--;
                }
                else if (depth == 0 && t.StartsWith("else")) return;
                i++;
            }
        }

        private static int FindBlockEnd(List<string> lines, int start)
        {
            int depth = 0;
            for (int i = start; i < lines.Count; i++)
            {
                string t = (lines[i] ?? "").Trim().ToLowerInvariant();
                if (t.StartsWith("if ") || t.StartsWith("for ") || t.StartsWith("while ")) depth++;
                else if (t.StartsWith("endif") || t.StartsWith("endfor") || t.StartsWith("endwhile"))
                {
                    if (depth == 0) return i;
                    depth--;
                }
            }
            return lines.Count;
        }

        private static bool IsIdentifier(string s)
        {
            if (string.IsNullOrEmpty(s) || !char.IsLetter(s[0]) && s[0] != '_') return false;
            foreach (char c in s) if (!char.IsLetterOrDigit(c) && c != '_') return false;
            return true;
        }

        private static int FindTopLevelAssign(string line)
        {
            int depth = 0;
            bool quote = false;
            for (int i = 0; i + 1 < line.Length; i++)
            {
                char c = line[i];
                if (c == '\'') quote = !quote;
                if (quote) continue;
                if (c == '(') depth++;
                else if (c == ')') depth--;
                else if (depth == 0 && c == ':' && line[i + 1] == '=') return i;
            }
            return -1;
        }

        private static List<string> SplitArgs(string text)
        {
            List<string> args = new List<string>();
            int depth = 0;
            bool quote = false;
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\'') quote = !quote;
                if (quote) continue;
                if (c == '(' || c == '[') depth++;
                else if (c == ')' || c == ']') depth--;
                else if (c == ',' && depth == 0)
                {
                    args.Add(text.Substring(start, i - start).Trim());
                    start = i + 1;
                }
            }
            string last = text.Substring(start).Trim();
            if (last.Length > 0 || args.Count > 0) args.Add(last);
            return args;
        }

        #region Expression evaluator

        private sealed class Token
        {
            internal string Text;
            internal char Kind; // n=number, s=string, i=identifier, o=operator
        }

        private List<Token> Tokenize(string expr)
        {
            List<Token> tokens = new List<Token>();
            int i = 0;
            while (i < expr.Length)
            {
                char c = expr[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '\'')
                {
                    int j = i + 1;
                    StringBuilder sb = new StringBuilder();
                    while (j < expr.Length && expr[j] != '\'')
                    {
                        if (expr[j] == '\\' && j + 1 < expr.Length) j++;
                        sb.Append(expr[j]);
                        j++;
                    }
                    tokens.Add(new Token { Kind = 's', Text = sb.ToString() });
                    i = j + 1;
                    continue;
                }
                if (char.IsDigit(c) || c == '.' && i + 1 < expr.Length && char.IsDigit(expr[i + 1]))
                {
                    int j = i;
                    while (j < expr.Length && (char.IsDigit(expr[j]) || expr[j] == '.' || expr[j] == 'e' || expr[j] == 'E' ||
                           ((expr[j] == '+' || expr[j] == '-') && j > i && (expr[j - 1] == 'e' || expr[j - 1] == 'E')))) j++;
                    tokens.Add(new Token { Kind = 'n', Text = expr.Substring(i, j - i) });
                    i = j;
                    continue;
                }
                if (char.IsLetter(c) || c == '_')
                {
                    int j = i;
                    while (j < expr.Length && (char.IsLetterOrDigit(expr[j]) || expr[j] == '_')) j++;
                    tokens.Add(new Token { Kind = 'i', Text = expr.Substring(i, j - i) });
                    i = j;
                    continue;
                }
                string two = i + 1 < expr.Length ? expr.Substring(i, 2) : "";
                if (two == "<=" || two == ">=" || two == "<>" || two == "==")
                {
                    tokens.Add(new Token { Kind = 'o', Text = two == "==" ? "=" : two });
                    i += 2;
                    continue;
                }
                tokens.Add(new Token { Kind = 'o', Text = c.ToString() });
                i++;
            }
            return tokens;
        }

        private int tokenPos;
        private List<Token> tokens;

        private object Eval(string expr)
        {
            tokens = Tokenize(expr ?? "");
            tokenPos = 0;
            object value = ParseOr();
            return value;
        }

        private Token Peek()
        {
            return tokenPos < tokens.Count ? tokens[tokenPos] : null;
        }

        private bool Consume(string text)
        {
            Token t = Peek();
            if (t != null && t.Text == text) { tokenPos++; return true; }
            return false;
        }

        private object ParseOr()
        {
            object left = ParseAnd();
            while (true)
            {
                Token t = Peek();
                if (t == null || t.Text.ToLowerInvariant() != "or") break;
                tokenPos++;
                object right = ParseAnd();
                left = ToDouble(left) != 0 || ToDouble(right) != 0 ? 1.0 : 0.0;
            }
            return left;
        }

        private object ParseAnd()
        {
            object left = ParseComparison();
            while (true)
            {
                Token t = Peek();
                if (t == null || t.Text.ToLowerInvariant() != "and") break;
                tokenPos++;
                object right = ParseComparison();
                left = ToDouble(left) != 0 && ToDouble(right) != 0 ? 1.0 : 0.0;
            }
            return left;
        }

        private object ParseComparison()
        {
            object left = ParseAdd();
            while (true)
            {
                Token t = Peek();
                if (t == null) break;
                string op = t.Text;
                if (op != "=" && op != "<>" && op != "<" && op != ">" && op != "<=" && op != ">=") break;
                tokenPos++;
                object right = ParseAdd();
                bool lIsText = left is string, rIsText = right is string;
                int cmp;
                if (lIsText || rIsText)
                    cmp = string.Compare(Convert.ToString(left, CultureInfo.InvariantCulture),
                        Convert.ToString(right, CultureInfo.InvariantCulture), StringComparison.Ordinal);
                else cmp = ToDouble(left).CompareTo(ToDouble(right));
                bool result = op == "=" ? cmp == 0 : op == "<>" ? cmp != 0 :
                              op == "<" ? cmp < 0 : op == ">" ? cmp > 0 :
                              op == "<=" ? cmp <= 0 : cmp >= 0;
                left = result ? 1.0 : 0.0;
            }
            return left;
        }

        private object ParseAdd()
        {
            object left = ParseMul();
            while (true)
            {
                Token t = Peek();
                if (t == null || (t.Text != "+" && t.Text != "-")) break;
                string op = t.Text;
                tokenPos++;
                object right = ParseMul();
                if (op == "+")
                    left = left is string || right is string
                        ? (object)(Convert.ToString(left, CultureInfo.InvariantCulture) + Convert.ToString(right, CultureInfo.InvariantCulture))
                        : (object)(ToDouble(left) + ToDouble(right));
                else left = ToDouble(left) - ToDouble(right);
            }
            return left;
        }

        private object ParseMul()
        {
            object left = ParseUnary();
            while (true)
            {
                Token t = Peek();
                if (t == null || (t.Text != "*" && t.Text != "/")) break;
                string op = t.Text;
                tokenPos++;
                object right = ParseUnary();
                left = op == "*" ? ToDouble(left) * ToDouble(right) : ToDouble(left) / ToDouble(right);
            }
            return left;
        }

        private object ParseUnary()
        {
            Token t = Peek();
            if (t != null && t.Text == "-") { tokenPos++; return -ToDouble(ParseUnary()); }
            if (t != null && t.Text != null && t.Text.ToLowerInvariant() == "not") { tokenPos++; return ToDouble(ParseUnary()) == 0 ? 1.0 : 0.0; }
            return ParsePrimary();
        }

        private object ParsePrimary()
        {
            Token t = Peek();
            if (t == null) throw Error("Unexpected end of expression.");
            tokenPos++;
            if (t.Kind == 'n')
                return double.Parse(t.Text, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (t.Kind == 's')
                return t.Text;
            if (t.Text == "(")
            {
                object v = ParseOr();
                if (!Consume(")")) throw Error("Missing closing parenthesis in expression.");
                return v;
            }
            if (t.Kind == 'i')
            {
                if (Consume("("))
                {
                    List<object> args = new List<object>();
                    if (!Consume(")"))
                    {
                        do { args.Add(ParseOr()); } while (Consume(","));
                        if (!Consume(")")) throw Error("Missing ')' in function call " + t.Text);
                    }
                    return CallFunction(t.Text.ToLowerInvariant(), args);
                }
                object value;
                CvTuple tuple;
                CvObject obj;
                CvHandle handle;
                if (ctx.TryGetCtrl(t.Text, out tuple)) value = tuple;
                else if (ctx.TryGetIconic(t.Text, out obj)) value = obj;
                else if (ctx.Handles.TryGetValue(t.Text, out handle)) value = handle;
                else throw Error("Unknown variable '" + t.Text + "'.");
                if (Consume("["))
                {
                    double idx = ToDouble(ParseOr());
                    if (!Consume("]")) throw Error("Missing ']' in index expression.");
                    CvTuple tv = ToTuple(value);
                    int i = (int)idx;
                    return i >= 0 && i < tv.Length ? ToTuple(tv[i].D) : new CvTuple();
                }
                return value;
            }
            throw Error("Unexpected token '" + t.Text + "' in expression.");
        }

        private object CallFunction(string name, List<object> args)
        {
            double x = args.Count > 0 ? ToDouble(args[0]) : 0;
            switch (name)
            {
                case "rad": return x * Math.PI / 180.0;
                case "deg": return x * 180.0 / Math.PI;
                case "sin": return Math.Sin(x);
                case "cos": return Math.Cos(x);
                case "tan": return Math.Tan(x);
                case "asin": return Math.Asin(x);
                case "acos": return Math.Acos(x);
                case "atan": return Math.Atan(x);
                case "abs": return Math.Abs(x);
                case "sqrt": return Math.Sqrt(x);
                case "exp": return Math.Exp(x);
                case "log": return Math.Log(x);
                case "round": return Math.Round(x);
                case "trunc": return Math.Truncate(x);
                case "floor": return Math.Floor(x);
                case "ceil": return Math.Ceiling(x);
                case "max": return args.Count > 1 ? Math.Max(x, ToDouble(args[1])) : x;
                case "min": return args.Count > 1 ? Math.Min(x, ToDouble(args[1])) : x;
                case "tuple_length":
                case "length": return ToTuple(args.Count > 0 ? args[0] : new CvTuple()).Length;
                case "size": return ToTuple(args.Count > 0 ? args[0] : new CvTuple()).Length;
                case "real": return x;
                case "int": return (int)x;
                case "string": return Convert.ToString(args.Count > 0 ? args[0] : "", CultureInfo.InvariantCulture);
                default: throw Error("Unsupported CvDev function '" + name + "'.");
            }
        }

        private static double ToDouble(object value)
        {
            if (value is double) return (double)value;
            if (value is int) return (int)value;
            if (value is string)
            {
                double d;
                return double.TryParse((string)value, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0;
            }
            CvTuple t = value as CvTuple;
            return t != null ? CvCompatUtil.ToDouble(t) : 0;
        }

        private static bool ToBool(object value)
        {
            if (value is string) return ((string)value).Length > 0 && (string)value != "false" && (string)value != "0";
            return ToDouble(value) != 0;
        }

        private static CvTuple ToTuple(object value)
        {
            CvTuple t = value as CvTuple;
            if (t != null) return t;
            if (value is string) return new CvTuple((string)value);
            if (value is double) return new CvTuple((double)value);
            if (value is int) return new CvTuple((int)value);
            if (value is CvHandle) return new CvTuple((CvHandle)value);
            return new CvTuple(Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        private static CvObject ToObject(object value)
        {
            CvObject o = value as CvObject;
            return o ?? new CvObject();
        }

        #endregion

        #region Operator dispatch

        private static readonly Dictionary<string, int[]> s_outputs = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "read_image", new[] { 0 } },
            { "threshold", new[] { 1 } },
            { "reduce_domain", new[] { 2 } },
            { "connection", new[] { 1 } },
            { "select_shape", new[] { 1 } },
            { "area_center", new[] { 1, 2, 3 } },
            { "gen_rectangle1", new[] { 0 } },
            { "gen_rectangle2", new[] { 0 } },
            { "gen_circle", new[] { 0 } },
            { "affine_trans_point_2d", new[] { 3, 4 } },
            { "find_shape_model", new[] { 9, 10, 11, 12 } },
            { "find_scaled_shape_model", new[] { 12, 13, 14, 15, 16 } },
            { "create_shape_model", new[] { 9 } },
            { "create_scaled_shape_model", new[] { 12 } },
            { "create_ncc_model", new[] { 6 } },
            { "find_ncc_model", new[] { 9, 10, 11, 12 } },
            { "crop_domain", new[] { 1 } },
            { "binary_threshold", new[] { 1, 4 } },
            { "open_window", new[] { 7 } },
            { "tuple_concat", new[] { 2 } },
            { "get_image_size", new[] { 1, 2 } },
            { "gen_cross_contour_xld", new[] { 0 } }
        };

        private void ExecuteOperator(string name, List<string> rawArgs)
        {
            int[] outputIndices;
            if (!s_outputs.TryGetValue(name, out outputIndices)) outputIndices = new int[0];

            object[] args = new object[rawArgs.Count];
            string[] outNames = new string[rawArgs.Count];
            HashSet<int> outSet = new HashSet<int>(outputIndices);
            for (int i = 0; i < rawArgs.Count; i++)
            {
                if (outSet.Contains(i)) outNames[i] = rawArgs[i].Trim();
                else args[i] = Eval(rawArgs[i]);
            }

            switch (name)
            {
                case "read_image":
                    DispatchReadImage(args, outNames); break;
                case "threshold":
                    CvOperatorSet.Threshold(ToObject(args[0]), out CvObject region, ToTuple(args[2]), ToTuple(args[3]));
                    Assign(outNames[1], region); break;
                case "reduce_domain":
                    CvOperatorSet.ReduceDomain(ToObject(args[0]), ToObject(args[1]), out CvObject reduced);
                    Assign(outNames[2], reduced); break;
                case "connection":
                    CvOperatorSet.Connection(ToObject(args[0]), out CvObject connected);
                    Assign(outNames[1], connected); break;
                case "select_shape":
                    DispatchSelectShape(args, outNames); break;
                case "area_center":
                    CvOperatorSet.AreaCenter(ToObject(args[0]), out CvTuple area, out CvTuple row, out CvTuple col);
                    Assign(outNames[1], area); Assign(outNames[2], row); Assign(outNames[3], col); break;
                case "gen_rectangle1":
                    CvOperatorSet.GenRectangle1(out CvObject rect1, ToTuple(args[1]), ToTuple(args[2]), ToTuple(args[3]), ToTuple(args[4]));
                    Assign(outNames[0], rect1); break;
                case "gen_rectangle2":
                    CvOperatorSet.GenRectangle2(out CvObject rect2, ToTuple(args[1]), ToTuple(args[2]), ToTuple(args[3]), ToTuple(args[4]), ToTuple(args[5]));
                    Assign(outNames[0], rect2); break;
                case "gen_circle":
                    CvOperatorSet.GenCircle(out CvObject circle, ToTuple(args[1]), ToTuple(args[2]), ToTuple(args[3]));
                    Assign(outNames[0], circle); break;
                case "affine_trans_point_2d":
                    CvOperatorSet.AffineTransPoint2d(ToTuple(args[0]), ToTuple(args[1]), ToTuple(args[2]), out CvTuple qx, out CvTuple qy);
                    Assign(outNames[3], qx); Assign(outNames[4], qy); break;
                case "find_shape_model":
                    DispatchFindShapeModel(args, outNames, false); break;
                case "find_scaled_shape_model":
                    DispatchFindShapeModel(args, outNames, true); break;
                case "create_shape_model":
                    DispatchCreateShapeModel(args, outNames, false); break;
                case "create_scaled_shape_model":
                    DispatchCreateShapeModel(args, outNames, true); break;
                case "create_ncc_model":
                    DispatchCreateNccModel(args, outNames); break;
                case "find_ncc_model":
                    DispatchFindNccModel(args, outNames); break;
                case "write_image":
                    CvOperatorSet.WriteImage(ToObject(args[0]), ToTuple(args[1]), ToTuple(args[2]), ToTuple(args[3])); break;
                case "crop_domain":
                    Assign(outNames[1], new CvImage(ToObject(args[0])).CropDomain()); break;
                case "binary_threshold":
                    CvOperatorSet.BinaryThreshold(ToObject(args[0]), out CvObject btRegion, ToTuple(args[2]), ToTuple(args[3]), out CvTuple used);
                    Assign(outNames[1], btRegion); Assign(outNames[4], used); break;
                case "open_window":
                    CvOperatorSet.OpenWindow(ToTuple(args[0]), ToTuple(args[1]), ToTuple(args[2]), ToTuple(args[3]),
                        ToTuple(args[4]), ToTuple(args[5]), ToTuple(args[6]), out CvTuple window);
                    Assign(outNames[7], window); break;
                case "tuple_concat":
                    CvOperatorSet.TupleConcat(ToTuple(args[0]), ToTuple(args[1]), out CvTuple concat);
                    Assign(outNames[2], concat); break;
                case "get_image_size":
                    CvOperatorSet.GetImageSize(ToObject(args[0]), out CvTuple iw, out CvTuple ih);
                    Assign(outNames[1], iw); Assign(outNames[2], ih); break;
                case "gen_cross_contour_xld":
                    CvOperatorSet.GenCrossContourXld(out CvObject cross, ToTuple(args[1]), ToTuple(args[2]), ToTuple(args[3]), ToTuple(args[4]));
                    Assign(outNames[0], cross); break;
                case "disp_obj":
                case "dev_display":
                    CvOperatorSet.DispObj(ToObject(args[0]), args.Length > 1 ? ToTuple(args[1]) : new CvTuple(-1)); break;
                case "set_system":
                    CvSystem.SetSystem(ToTuple(args[0]), ToTuple(args[1])); break;
                case "stop":
                case "wait_seconds":
                    break;
                default:
                    throw Error("Unsupported CvDev operator '" + name + "'. The lightweight interpreter supports: " +
                        "read_image, threshold, reduce_domain, connection, select_shape, find_shape_model, " +
                        "find_scaled_shape_model, area_center, gen_rectangle1/2, gen_circle, " +
                        "affine_trans_point_2d, write_image, crop_domain, binary_threshold, tuple_concat, " +
                        "create_shape_model, create_ncc_model, find_ncc_model, open_window, disp_obj.");
            }
        }

        private void Assign(string name, object value)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (value is CvObject) ctx.SetIconic(name, (CvObject)value);
            else ctx.SetCtrl(name, ToTuple(value));
        }

        private void DispatchReadImage(object[] args, string[] outNames)
        {
            CvOperatorSet.ReadImage(out CvObject image, ToTuple(args[1]));
            Assign(outNames[0], image);
        }

        private void DispatchSelectShape(object[] args, string[] outNames)
        {
            CvObject regions = ToObject(args[0]);
            CvObject selected = new CvObject();
            try
            {
                int count = regions.CountObj();
                for (int i = 0; i < count; i++)
                {
                    CvObject one = regions[new CvTuple(i)];
                    CvRegion region = one as CvRegion ?? new CvRegion(one);
                    double area = CvCompatUtil.ToDouble(region.Area);
                    double min = ToDouble(args[4]), max = ToDouble(args[5]);
                    if (area >= min && area <= max)
                        selected = selected.CountObj() == 0 ? one : selected.ConcatObj(one);
                }
            }
            catch { }
            Assign(outNames[1], selected);
        }

        private void DispatchCreateShapeModel(object[] args, string[] outNames, bool scaled)
        {
            CvImage template = new CvImage(ToObject(args[0]));
            CvShapeModel model = new CvShapeModel();
            if (scaled)
            {
                model.CreateScaledShapeModel(template,
                    ToTuple(args[1]), ToDouble(args[2]), ToDouble(args[3]), ToTuple(args[4]),
                    ToDouble(args[5]), ToDouble(args[6]), ToTuple(args[7]), ToTuple(args[8]),
                    CvCompatUtil.ToStr(args[9]), ToTuple(args[10]), ToTuple(args[11]));
                // args layout: 8=optimization, 9=metric, 10=contrast, 11=minContrast, 12=ModelID
            }
            else
            {
                model.CreateShapeModel(template,
                    ToTuple(args[1]), ToDouble(args[2]), ToDouble(args[3]), ToTuple(args[4]),
                    ToTuple(args[5]), CvCompatUtil.ToStr(args[6]), ToTuple(args[7]), ToTuple(args[8]));
            }
            CvTuple handle = new CvTuple((CvHandle)model);
            Assign(outNames[outNames.Length - 1], handle);
            ctx.Handles[outNames[outNames.Length - 1]] = model;
        }

        private void DispatchFindNccModel(object[] args, string[] outNames)
        {
            CvTuple modelTuple = ToTuple(args[1]);
            CvOperatorSet.FindNccModel(ToObject(args[0]), modelTuple, ToTuple(args[2]), ToTuple(args[3]),
                ToTuple(args[4]), ToTuple(args[5]), ToTuple(args[6]), ToTuple(args[7]), ToTuple(args[8]),
                out CvTuple nr, out CvTuple nc, out CvTuple na, out CvTuple ns);

            // CvOperatorSet keeps its own model registry. If the model was created by
            // create_ncc_model in this interpreter, fall back to the instance implementation.
            if (nr.Length == 0)
            {
                CvNCCModel model = null;
                CvHandle h = modelTuple.H;
                if (h is CvNCCModel) model = h as CvNCCModel;
                if (model == null)
                    foreach (var kv in ctx.Handles)
                    {
                        CvNCCModel m = kv.Value as CvNCCModel;
                        if (m != null && (object.ReferenceEquals(m, h) ||
                            h == null && m.Handle == modelTuple.IP)) { model = m; break; }
                    }
                if (model != null)
                    model.FindNccModel(new CvImage(ToObject(args[0])),
                        ToDouble(args[2]), ToDouble(args[3]), ToDouble(args[4]), ToInt(args[5]),
                        ToDouble(args[6]), CvCompatUtil.ToStr(args[7]), ToTuple(args[8]),
                        out nr, out nc, out na, out ns);
            }
            Assign(outNames[9], nr); Assign(outNames[10], nc); Assign(outNames[11], na); Assign(outNames[12], ns);
        }

        private void DispatchCreateNccModel(object[] args, string[] outNames)
        {
            CvImage template = new CvImage(ToObject(args[0]));
            CvNCCModel model = new CvNCCModel();
            model.CreateNccModel(template, ToTuple(args[1]), ToDouble(args[2]), ToDouble(args[3]),
                ToTuple(args[4]), CvCompatUtil.ToStr(args[5]));
            CvTuple handle = new CvTuple((CvHandle)model);
            Assign(outNames[6], handle);
            ctx.Handles[outNames[6]] = model;
        }

        private void DispatchFindShapeModel(object[] args, string[] outNames, bool scaled)
        {
            CvShapeModel[] models = FindModels(ToTuple(args[1]));
            CvTuple row, col, angle, scale, score;
            if (models.Length > 0)
            {
                models[0].FindScaledShapeModel(new CvImage(ToObject(args[0])),
                    ToDouble(args[2]), ToDouble(args[3]),
                    scaled ? ToDouble(args[4]) : 1, scaled ? ToDouble(args[5]) : 1,
                    ToTuple(args[scaled ? 6 : 4]), ToInt(args[scaled ? 7 : 5]),
                    ToDouble(args[scaled ? 8 : 6]), ToTuple(args[scaled ? 9 : 7]),
                    ToTuple(args[scaled ? 10 : 8]), ToDouble(args[scaled ? 11 : 9]),
                    out row, out col, out angle, out scale, out score);
            }
            else
            {
                // Model created by CvOperatorSet: delegate to the static implementation.
                CvOperatorSet.FindScaledShapeModel(ToObject(args[0]), ToTuple(args[1]),
                    ToTuple(args[2]), ToTuple(args[3]),
                    scaled ? ToTuple(args[4]) : new CvTuple(1),
                    scaled ? ToTuple(args[5]) : new CvTuple(1),
                    ToTuple(args[scaled ? 6 : 4]), ToTuple(args[scaled ? 7 : 5]),
                    ToTuple(args[scaled ? 8 : 6]), ToTuple(args[scaled ? 9 : 7]),
                    ToTuple(args[scaled ? 10 : 8]), ToTuple(args[scaled ? 11 : 9]),
                    out row, out col, out angle, out scale, out score);
            }
            int offset = scaled ? 12 : 9;
            Assign(outNames[offset], row);
            Assign(outNames[offset + 1], col);
            Assign(outNames[offset + 2], angle);
            if (scaled) Assign(outNames[offset + 3], scale);
            Assign(outNames[offset + (scaled ? 4 : 3)], score);
        }

        private CvShapeModel[] FindModels(CvTuple handleTuple)
        {
            List<CvShapeModel> result = new List<CvShapeModel>();
            if (handleTuple == null) return result.ToArray();
            CvHandle h = handleTuple.H;
            CvShapeModel model = h as CvShapeModel;
            if (model != null) result.Add(model);
            IntPtr handleValue = h != null ? h.Handle : handleTuple.IP;
            foreach (var kv in ctx.Handles)
            {
                CvShapeModel m = kv.Value as CvShapeModel;
                if (m != null && (object.ReferenceEquals(m, h) || h == null && m.Handle == handleValue)
                    && result.IndexOf(m) < 0) result.Add(m);
            }
            return result.ToArray();
        }

        private static int ToInt(object value) { return (int)Math.Round(ToDouble(value)); }

        #endregion
    }

    #endregion
}
