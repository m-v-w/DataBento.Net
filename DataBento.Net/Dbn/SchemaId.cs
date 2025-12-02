using System.ComponentModel;

namespace DataBento.Net.Dbn;

public enum SchemaId : ushort
{
    [Description("mbp-1")]
    Mbp1=1,
    [Description("definition")]
    InstrumentDef = 0x13,
    [Description("trades")]
    Trades = 0x00,
    [Description("cmbp-1")]
    Cmbp1 = 0xB1,
    [Description("bbo-1s")]
    Bbo1S = 0xC3,
    [Description("cbbo-1s")]
    Cbbo1S = 0xC0,
    [Description("bbo-1m")]
    Bbo1M = 0xC4,
    [Description("cbbo-1m")]
    Cbbo1M = 0xC1,
    Live=65535
}
