namespace YPool.Common.Protocol;

public enum FrameKind : byte
{
    Open = (byte)'o',
    Fail = (byte)'f',
    Close = (byte)'c',
    Data = (byte)'d',
    LargeData = (byte)'e',
    Exit = (byte)'X',
}
