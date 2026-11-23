// Core/Common/Result.cs
// Pure C# — NO UnityEngine dependency
// Discriminated union: hàm Core không ném exception — luôn trả Result<T>.

using System;

namespace CardGame.Core.Common
{
    /// <summary>
    /// Kết quả kiểu generic. Dùng thay cho exception trong mọi hàm Core.
    /// </summary>
    public readonly struct Result<T>
    {
        public readonly bool  IsOk;
        public readonly T     Value;
        public readonly string Error;

        private Result(bool ok, T value, string error)
        {
            IsOk  = ok;
            Value = value;
            Error = error;
        }

        public static Result<T> Ok(T value)      => new Result<T>(true,  value,   null);
        public static Result<T> Fail(string msg) => new Result<T>(false, default, msg);

        /// <summary>Transform Ok value; propagate Fail unchanged.</summary>
        public Result<TOut> Map<TOut>(Func<T, TOut> fn) =>
            IsOk ? Result<TOut>.Ok(fn(Value)) : Result<TOut>.Fail(Error);

        /// <summary>Throws if Fail — dùng trong tests hoặc guaranteed paths.</summary>
        public T Unwrap()
        {
            if (!IsOk) throw new InvalidOperationException($"Result.Unwrap on failure: {Error}");
            return Value;
        }

        public override string ToString() => IsOk ? $"Ok({Value})" : $"Fail({Error})";
    }

    /// <summary>Non-generic Result cho operations không trả giá trị.</summary>
    public readonly struct Result
    {
        public readonly bool   IsOk;
        public readonly string Error;

        private Result(bool ok, string error) { IsOk = ok; Error = error; }

        public static readonly Result Ok           = new Result(true, null);
        public static          Result Fail(string e) => new Result(false, e);

        public override string ToString() => IsOk ? "Ok" : $"Fail({Error})";
    }
}
