"""Extract the actual cBot buffer methods into a fixture-driven, account-free host."""
from pathlib import Path

root = Path(__file__).resolve().parents[1]
source = (root / 'cbot/Waqaar_cTrader_CLOUD_VPS_RELAY_v1_026.cs').read_text()
def method(signature):
    start = source.index(signature)
    line_end = source.index('\n', start)
    if '=>' in source[start:line_end]:
        return source[start:line_end] + '\n'
    brace = source.index('{', start)
    depth = 0
    for end in range(brace, len(source)):
        depth += (source[end] == '{') - (source[end] == '}')
        if depth == 0:
            return source[start:end + 1] + '\n'
    raise ValueError(signature)

body = ''.join(method(s) for s in ['string SanitizedSymbol(', 'double Pip(Symbol s)',
       'double ReportPip(', 'double Price(', 'double EmergencySlBufferPipsForSymbol(', 'double BrokerSl('])
body = body.replace('PortMath.', 'Bot.PortMath.').replace('SignalCodec.', 'Bot.SignalCodec.')
header = '''using System;
using System.Linq;
using System.Text.Json;
using Bot=cAlgo.Robots.WaqaarTvTelegramExecutorCloud;
public sealed class Asset { public string Name; public Asset(string n){Name=n;} }
public sealed class Symbol { public string Name;public Asset BaseAsset,QuoteAsset;public int Digits;public double TickSize; }
public sealed class Host {
public double InpFxPipSize=.0001,InpJpyPipSize=.01,InpXauJpyPipSize=10,InpXauPipSize=.1,InpXagPipSize=.01,InpExoticPipSize=.0001;
public double InpEmergencySlBufferPipsFxJpy=1,InpEmergencySlBufferPipsXau=5;
public bool InpUseEmergencySlBuffer=true;
public string InpBrokerSymbolPrefix="",InpBrokerSymbolSuffix="";
'''
tail = '''public double Apply(Symbol s,int dir,double sl)=>BrokerSl(s,dir,sl);
public double Unit(Symbol s)=>ReportPip(s);
public double Amount(Symbol s)=>EmergencySlBufferPipsForSymbol(s);
}
public static class Program {
static int count;
static void Check(bool value,string name){count++;if(!value)throw new Exception(name);}
static bool Near(double a,double b)=>Math.Abs(a-b)<1e-8;
public static void Main(string[] args){
var h=new Host();
using(var doc=JsonDocument.Parse(System.IO.File.ReadAllText(args[0])))foreach(var c in doc.RootElement.EnumerateArray()){
var s=new Symbol{Name=c.GetProperty("name").GetString(),BaseAsset=new Asset(c.GetProperty("base").GetString()),QuoteAsset=new Asset(c.GetProperty("quote").GetString()),Digits=c.GetProperty("digits").GetInt32()};
s.TickSize=Math.Pow(10,-s.Digits);double sl=c.GetProperty("sl").GetDouble();
Check(Near(h.Unit(s),c.GetProperty("pip").GetDouble()),s.Name+" pip size");
Check(Near(h.Amount(s),c.GetProperty("buffer").GetDouble()),s.Name+" buffer group");
Check(Near(h.Apply(s,1,sl),c.GetProperty("buy").GetDouble()),s.Name+" buy stop");
Check(Near(h.Apply(s,-1,sl),c.GetProperty("sell").GetDouble()),s.Name+" sell stop");
h.InpUseEmergencySlBuffer=false;Check(Near(h.Apply(s,1,sl),sl),s.Name+" disabled buffer");h.InpUseEmergencySlBuffer=true;
}
var gold=new Symbol{Name="XAUJPYm",BaseAsset=new Asset("XAU"),QuoteAsset=new Asset("JPY"),Digits=2,TickSize=.01};
h.InpXauJpyPipSize=2;Check(Near(h.Apply(gold,1,500000),499990),"custom gold/JPY unit");
h.InpEmergencySlBufferPipsXau=0;Check(Near(h.Apply(gold,-1,500000),500000),"zero gold buffer");
foreach(var pair in new[]{("InpEmergencySlBufferPipsFxJpy",1d),("InpEmergencySlBufferPipsXau",5d)}){
var a=typeof(Bot).GetProperty(pair.Item1).GetCustomAttributes(typeof(cAlgo.API.ParameterAttribute),true).Cast<cAlgo.API.ParameterAttribute>().Single();
Check(Convert.ToDouble(a.DefaultValue)==pair.Item2,"input default");}
Check(typeof(Bot).GetProperty("InpEmergencySlBufferPips")==null,"obsolete input removed");
Console.WriteLine("PASS: "+count+" cloud buffer checks, using actual production methods. No orders sent.");
}}
'''
(root / 'tests/cbot-buffer/PolicyHost.generated.cs').write_text(header + body + tail)
