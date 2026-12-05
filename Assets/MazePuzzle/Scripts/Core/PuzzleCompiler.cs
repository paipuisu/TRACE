using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MazePuzzle
{
    // ソースコードの構文エラー（行番号つき）を表す例外
    public sealed class SyntaxError : Exception
    {
        public int Line { get; }
        public SyntaxError(int line, string message) : base(message) => Line = line;
    }

    // コンパイル後の内部命令種別
    internal enum Op { Forward, Left, Right, Test, Floor, SetFloor, Compare, Set, Jump }

    // 変数・数値どうしの比較演算子
    internal enum CompareOp { Eq, Ne, Lt, Le, Gt, Ge }

    // 実行エンジン（Machine）が1ステップずつ解釈する命令データ
    internal sealed class Instruction
    {
        public Op Op;
        public int Line, Offset, Target, TrueTarget;
        public bool Equal;
        public FloorMark FloorMark;
        // 変数代入（Set）・数値比較（Compare）で使う被演算子と演算種別
        public bool LeftIsVar, RightIsVar;
        public int LeftValue, RightValue;
        public int ArithOp; // 0: 単純代入, +1: 加算, -1: 減算
        public CompareOp Compare;
    }

    // コンパイル済みのプログラム本体とスコア（実質命令数）・変数スロット情報
    public sealed class PuzzleProgram
    {
        internal readonly List<Instruction> Code = new List<Instruction>();
        internal readonly Dictionary<string, int> VariableSlots = new Dictionary<string, int>();
        public int LineScore { get; internal set; }
        public int VariableCount => VariableSlots.Count;
    }

    // プレイヤーが書いたコードを実行可能な命令列（PuzzleProgram）へ変換するコンパイラ
    public sealed class PuzzleCompiler
    {
        private struct Token
        {
            public string Text;
            public int Line;
        }

        private sealed class ConditionBranches
        {
            public readonly List<Instruction> OnTrue = new List<Instruction>();
            public readonly List<Instruction> OnFalse = new List<Instruction>();
        }

        // 変数名として使えない予約語一覧
        private static readonly HashSet<string> ReservedWords = new HashSet<string>
        {
            "front", "left", "right", "wall",
            "if", "else",
            "goStraight", "turnLeft", "turnRight"
        };

        // 改行・空白・識別子・数値・2文字演算子・1文字記号に分割する字句解析用の正規表現
        private static readonly Regex Lexer = new Regex(@"//[^\n]*|\n|[^\S\n]+|[A-Za-z_][A-Za-z_0-9]*|[0-9]+|==|!=|<=|>=|\+=|-=|&&|\|\||.");
        private readonly List<Token> tokens = new List<Token>();
        private readonly PuzzleProgram program = new PuzzleProgram();
        private int index;
        private Token Current => tokens[index];
        private Token Peek(int offset = 1) => index + offset < tokens.Count ? tokens[index + offset] : tokens[tokens.Count - 1];

        // ソース文字列をトークン列に分解する
        private PuzzleCompiler(string source)
        {
            int line = 1;
            foreach (Match match in Lexer.Matches(source.Replace("\r\n", "\n").Replace('\r', '\n')))
            {
                string word = match.Value;
                if (word.StartsWith("//", StringComparison.Ordinal)) continue;
                if (word == "\n" || !char.IsWhiteSpace(word[0]))
                    tokens.Add(new Token { Text = word, Line = line });
                if (word == "\n") line++;
            }
            tokens.Add(new Token { Text = "", Line = line });
        }

        // ソースコードをコンパイルし、エラーがあれば SyntaxError を投げる
        public static PuzzleProgram Compile(string source)
        {
            var parser = new PuzzleCompiler(source ?? "");
            parser.Statements();
            if (parser.Current.Text != "") throw parser.Error("対応する { がありません");
            if (parser.program.LineScore == 0) throw new SyntaxError(1, "命令を入力してください");
            return parser.program;
        }

        private SyntaxError Error(string message) => new SyntaxError(Current.Line, message);

        private static bool IsIdentifier(string text) =>
            !string.IsNullOrEmpty(text) && (char.IsLetter(text[0]) || text[0] == '_');

        private static bool IsDigits(string text) =>
            !string.IsNullOrEmpty(text) && char.IsDigit(text[0]);

        // 変数名に対応するスロット番号を返す（初出なら新しい番号を割り当て、初期値は実行時に 0）
        private int ResolveVariable(string name)
        {
            if (ReservedWords.Contains(name)) throw Error("予約語は変数名に使用できません：" + name);
            if (!IsIdentifier(name)) throw Error("無効な変数名：" + name);
            if (!program.VariableSlots.TryGetValue(name, out int slot))
            {
                slot = program.VariableSlots.Count;
                program.VariableSlots.Add(name, slot);
            }
            return slot;
        }

        // 現在のトークンが期待文字列なら消費して true を返す
        private bool Take(string text)
        {
            if (Current.Text != text) return false;
            index++;
            return true;
        }

        private void Require(string text)
        {
            if (!Take(text)) throw Error(text + " が必要です");
        }

        // 命令を1つ追加し、内部ジャンプ以外の命令数を LineScore に加算する
        private Instruction Emit(Op op, int line)
        {
            var instruction = new Instruction { Op = op, Line = line };
            program.Code.Add(instruction);
            if (op != Op.Jump) program.LineScore++;
            return instruction;
        }

        // 値（変数名または符号付き整数リテラル）を1つ読み取る
        private (bool isVar, int value) ParseOperand()
        {
            if (Take("-"))
            {
                if (!IsDigits(Current.Text)) throw Error("マイナスの後ろに数値が必要です");
                string digits = "-" + Current.Text;
                if (!int.TryParse(digits, out int neg)) throw Error("整数の範囲外です：" + digits);
                index++;
                return (false, neg);
            }
            if (IsDigits(Current.Text))
            {
                string digits = Current.Text;
                if (!int.TryParse(digits, out int num)) throw Error("整数の範囲外です：" + digits);
                index++;
                return (false, num);
            }
            if (IsIdentifier(Current.Text))
            {
                string name = Current.Text;
                int slot = ResolveVariable(name);
                index++;
                return (true, slot);
            }
            throw Error("数値または変数名が必要です");
        }

        // 命令列を末尾または '}' まで順に構文解析する
        private void Statements()
        {
            while (true)
            {
                while (Take("\n") || Take(";")) { }
                if (Current.Text == "" || Current.Text == "}") return;
                int line = Current.Line;
                string next = Peek().Text;
                if (Current.Text == "floor" && next == "=" && TryParseFloorMark(Peek(2).Text, out FloorMark mark))
                {
                    index += 3;
                    Instruction setFloor = Emit(Op.SetFloor, line);
                    setFloor.FloorMark = mark;
                }
                else if (next == "=" || next == "+=" || next == "-=") Assignment(line);
                else if (Take("if")) Conditional(line);
                else if (Take("goStraight")) Emit(Op.Forward, line);
                else if (Take("turnLeft")) Emit(Op.Left, line);
                else if (Take("turnRight")) Emit(Op.Right, line);
                else throw Error("未定義の命令：" + Current.Text);

                if (Current.Text != "" && Current.Text != "}" && Current.Text != ";" && Current.Text != "\n")
                    throw Error("命令の間に改行または ; が必要です");
            }
        }

        // 変数代入文（x = 値 / x = 値 ± 値 / x += 値 / x -= 値）を解析する
        private void Assignment(int line)
        {
            int dst = ResolveVariable(Current.Text);
            index++;
            Instruction set = Emit(Op.Set, line);
            set.Target = dst;

            if (Take("+="))
            {
                set.LeftIsVar = true;
                set.LeftValue = dst;
                set.ArithOp = 1;
                (set.RightIsVar, set.RightValue) = ParseOperand();
            }
            else if (Take("-="))
            {
                set.LeftIsVar = true;
                set.LeftValue = dst;
                set.ArithOp = -1;
                (set.RightIsVar, set.RightValue) = ParseOperand();
            }
            else
            {
                Require("=");
                (set.LeftIsVar, set.LeftValue) = ParseOperand();
                if (Take("+"))
                {
                    set.ArithOp = 1;
                    (set.RightIsVar, set.RightValue) = ParseOperand();
                }
                else if (Take("-"))
                {
                    set.ArithOp = -1;
                    (set.RightIsVar, set.RightValue) = ParseOperand();
                }
            }

            if (Current.Text == "+" || Current.Text == "-")
                throw Error("1つの代入文につき演算は1回までです");
        }

        // '{' 〜 '}' のブロックを解析する
        private void Block()
        {
            while (Take("\n")) { }
            Require("{");
            Statements();
            Require("}");
        }

        private bool ParseEquality()
        {
            if (Take("==")) return true;
            if (Take("!=")) return false;
            throw Error("== または != が必要です");
        }

        // 原子条件を解析して、その条件を評価する命令を発行する
        private Instruction ParseAtom()
        {
            int line = Current.Line;
            if (Current.Text == "left" || Current.Text == "right" || Current.Text == "front")
            {
                Instruction test = Emit(Op.Test, line);
                if (Take("left")) test.Offset = -1;
                else if (Take("right")) test.Offset = 1;
                else Take("front");
                test.Equal = ParseEquality();
                Require("wall");
                return test;
            }

            // 床の色名はこの位置でだけ定数として扱い、既存の整数変数名にも使える
            if (Current.Text == "floor" && TryParseFloorMark(Peek(2).Text, out FloorMark mark))
            {
                index++;
                Instruction test = Emit(Op.Floor, line);
                test.Equal = ParseEquality();
                test.FloorMark = mark;
                index++;
                return test;
            }

            if (!IsIdentifier(Current.Text) && !IsDigits(Current.Text) && Current.Text != "-")
                throw Error("front・left・right・floor、整数または変数名が必要です");

            Instruction cmp = Emit(Op.Compare, line);
            (cmp.LeftIsVar, cmp.LeftValue) = ParseOperand();
            if (Take("==")) cmp.Compare = CompareOp.Eq;
            else if (Take("!=")) cmp.Compare = CompareOp.Ne;
            else if (Take("<=")) cmp.Compare = CompareOp.Le;
            else if (Take(">=")) cmp.Compare = CompareOp.Ge;
            else if (Take("<")) cmp.Compare = CompareOp.Lt;
            else if (Take(">")) cmp.Compare = CompareOp.Gt;
            else throw Error("比較演算子（==, !=, <, <=, >, >=）が必要です");
            (cmp.RightIsVar, cmp.RightValue) = ParseOperand();
            return cmp;
        }

        private static bool TryParseFloorMark(string text, out FloorMark mark)
        {
            switch (text)
            {
                case "yellow": mark = FloorMark.Yellow; return true;
                case "green": mark = FloorMark.Green; return true;
                case "none": mark = FloorMark.None; return true;
                default: mark = FloorMark.None; return false;
            }
        }

        private ConditionBranches ParseConditionTerm()
        {
            if (Take("("))
            {
                ConditionBranches group = ParseCondition();
                Require(")");
                return group;
            }

            Instruction test = ParseAtom();
            var branches = new ConditionBranches();
            branches.OnTrue.Add(test);
            branches.OnFalse.Add(test);
            return branches;
        }

        // 左辺が真のときだけ右辺の判定へ進む
        private ConditionBranches ParseConjunction()
        {
            ConditionBranches branches = ParseConditionTerm();
            while (Take("&&"))
            {
                PointTrueBranches(branches.OnTrue, program.Code.Count);
                ConditionBranches right = ParseConditionTerm();
                branches.OnTrue.Clear();
                branches.OnTrue.AddRange(right.OnTrue);
                branches.OnFalse.AddRange(right.OnFalse);
            }
            return branches;
        }

        // 左辺が偽のときだけ右辺の判定へ進む
        private ConditionBranches ParseCondition()
        {
            ConditionBranches branches = ParseConjunction();
            while (Take("||"))
            {
                PointFalseBranches(branches.OnFalse, program.Code.Count);
                ConditionBranches right = ParseConjunction();
                branches.OnFalse.Clear();
                branches.OnFalse.AddRange(right.OnFalse);
                branches.OnTrue.AddRange(right.OnTrue);
            }
            return branches;
        }

        private static void PointTrueBranches(List<Instruction> branches, int target)
        {
            foreach (Instruction test in branches) test.TrueTarget = target;
        }

        private static void PointFalseBranches(List<Instruction> branches, int target)
        {
            foreach (Instruction test in branches) test.Target = target;
        }

        // if / else if / else を条件判定とジャンプ命令へ展開する
        private void Conditional(int line)
        {
            var exits = new List<Instruction>();
            while (true)
            {
                ConditionBranches branches = ParseCondition();
                PointTrueBranches(branches.OnTrue, program.Code.Count);
                Block();

                int separator = index;
                while (Take("\n")) { }
                if (!Take("else"))
                {
                    index = separator;
                    PointFalseBranches(branches.OnFalse, program.Code.Count);
                    break;
                }
                // 成立した分岐の末尾から if 文全体の終わりへ抜けるためのジャンプを予約する
                exits.Add(Emit(Op.Jump, line));
                PointFalseBranches(branches.OnFalse, program.Code.Count);
                while (Take("\n")) { }
                line = Current.Line;
                if (Take("if")) continue;
                Block();
                break;
            }
            // 予約していた全分岐の脱出先を if 文の直後に確定させる
            foreach (Instruction exit in exits) exit.Target = program.Code.Count;
        }
    }
}
