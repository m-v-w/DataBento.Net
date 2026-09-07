using DataBento.Net.Dbn;
using DataBento.Net.Dbn.SchemaRecords;
using DataBento.Net.Tcp;
using Microsoft.Extensions.Logging;

namespace DataBento.Net.History;

public class HistoryDbnReader<T> : ISubscriptionMsgHandler, ISystemMsgHandler, IDisposable, IAsyncDisposable
    where T : struct
{
    private readonly DbnStreamReader _reader;
    private readonly ILogger _logger;
    public Metadata? Metadata { get; private set; }
    public List<T> Records { get; } = new ();

    public HistoryDbnReader(Stream stream, ILogger logger)
    {
        _logger = logger;
        _reader = new DbnStreamReader(stream, this, this, logger);
    }

    public async Task Read(CancellationToken cancellationToken)
    {
        await _reader.Read(cancellationToken);
    }

    public void OnUpdate(RecordType type, ReadOnlySpan<byte> span)
    {
        if (typeof(T) == typeof(object))
        {
            Records.Add((T) RecordParser.SchemaRecordToObject(type, span, Metadata ?? throw new InvalidProgramException("Metadata not set")));
            return;
        }
        switch (type)
        {
            case RecordType.InstrumentDef:
                var version = (Metadata ?? throw new InvalidProgramException("Metadata not set")).Version;
                Records.Add(version switch 
                {
                    1 => InstrumentDefStructV1.UnsafeRead<T>(span),
                    _ => throw new NotSupportedException($"InstrumentDef not supported in version {Metadata?.Version}")
                });
                break;
            case RecordType.Mbp1:
            case RecordType.Cmbp1:
                Records.Add(Mbp1Struct.UnsafeRead<T>(span));
                break;
            case RecordType.Mbp0:
                Records.Add(TradesStruct.UnsafeRead<T>(span));
                break;
            case RecordType.Cbbo1S:
            case RecordType.Cbbo1M:
            case RecordType.Bbo1S:
            case RecordType.Bbo1M:
                Records.Add(Bbo1Struct.UnsafeRead<T>(span));
                break;
            default:
                throw new NotSupportedException($"unsupported type {type}");
        }
    }
    public void OnMetadata(Metadata metadata)
    {
        Metadata = metadata;
    }

    public ControlMsgResult Handle(SystemMessage systemMsg)
    {
        throw new NotSupportedException("System messages are not supported in history reader");
    }

    public ControlMsgResult Handle(ErrorMessage errorMsg)
    {
        throw new DbnSerializationError($"Error message {errorMsg.Error}");
    }

    public void Handle(SymbolMappingMsg symbolMappingMsg)
    {
        _logger.LogInformation("Symbol Mapping: {Mapping}", symbolMappingMsg);
    }

    public void Dispose()
    {
        _reader.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await _reader.DisposeAsync();
    }
}