using System;

namespace YPool.Data;

public sealed record BanSnapshot(BanType Type, DateTime Date, long Minutes, string Reason);
