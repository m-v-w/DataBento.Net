using DataBento.Net.Dbn;
using DataBento.Net.Utils;

namespace DataBento.Net.History;

public class InstrumentIdResolver
{
    private readonly Dictionary<uint, IdMappingInterval[]> _mapping;
    private readonly Dictionary<uint, int> _lastIndex = new();
    public InstrumentIdResolver(Metadata metadata)
    {
        _mapping = metadata.Mappings.SelectMany(x => x.Intervals.Select(interval => (interval, x.RawSymbol)))
            .GroupBy(x => uint.Parse(x.interval.Symbol))
            .ToDictionary(x => x.Key,
                x => x.Select(y => new IdMappingInterval(y.interval, y.RawSymbol))
                    .Order().ToArray());
    }
    
    public string Resolve(uint instrumentId, ulong timestamp)
    {
        if (!_mapping.TryGetValue(instrumentId, out var intervals))
            throw new InvalidOperationException($"Instrument ID {instrumentId} not found in mapping");
        var lastIndex = _lastIndex.GetValueOrDefault(instrumentId, 0);
        if(intervals[lastIndex].Contains(timestamp))
            return intervals[lastIndex].RawSymbol;
        for(var i=0; i<intervals.Length; i++)
        {
            var interval = intervals[i];
            if (!interval.Contains(timestamp)) 
                continue;
            _lastIndex[instrumentId] = i;
            return interval.RawSymbol;
        }
        throw new InvalidOperationException($"No mapping found for instrument ID {instrumentId} at timestamp {timestamp}");
    }
    private readonly struct IdMappingInterval : IComparable<IdMappingInterval>
    {
        private readonly ulong _start,_end;
        public readonly string RawSymbol;
        public IdMappingInterval(MappingInterval interval, string rawSymbol)
        : this(TimestampUtils.DateTimeToUnixNano(interval.StartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)),
            TimestampUtils.DateTimeToUnixNano(interval.EndDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc)),
            rawSymbol)
        {
        }
        public IdMappingInterval(ulong start, ulong end, string rawSymbol)
        {
            _start = start;
            _end = end;
            RawSymbol = rawSymbol;
        }
        public bool Contains(ulong timestamp) => _start <= timestamp && timestamp <= _end;

        public int CompareTo(IdMappingInterval other)
        {
            var startComparison = _start.CompareTo(other._start);
            if (startComparison != 0) return startComparison;
            var endComparison = _end.CompareTo(other._end);
            if (endComparison != 0) return endComparison;
            return string.Compare(RawSymbol, other.RawSymbol, StringComparison.Ordinal);
        }
    }
}
