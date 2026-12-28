namespace ZLibWrapper.Deflate;

public record struct PumpArguments(int Offset, int Count, DeflateLogic Logic)
{
    public PumpArguments(int offset, int count, DeflateRequestType requestType)
        : this(offset, count, new DeflateLogic(requestType))
    {
    }
};
