using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;
using Watchers.Core;
using Watchers.Tests;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

static class Program
{
    static readonly JsonSerializerOptions Json = new JsonSerializerOptions{IncludeFields=true};
    static int Main(string[] args)
    {
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root!=null&&!Directory.Exists(Path.Combine(root.FullName,"unity","Assets")))root=root.Parent;
        if(root==null)throw new DirectoryNotFoundException("Could not locate native/unity/Assets.");
        var sources=Directory.GetFiles(Path.Combine(root.FullName,"unity","Assets"),"*.cs",SearchOption.AllDirectories);
        int syntaxErrors=0;
        foreach(var file in sources) {
            var tree=CSharpSyntaxTree.ParseText(File.ReadAllText(file),new CSharpParseOptions(LanguageVersion.CSharp9),file);
            foreach(var error in tree.GetDiagnostics().Where(d=>d.Severity==DiagnosticSeverity.Error)){Console.WriteLine(error);syntaxErrors++;}
            if(args.Contains("--format")&&syntaxErrors==0)File.WriteAllText(file,tree.GetRoot().NormalizeWhitespace("    ","\n").ToFullString()+"\n");
        }
        Console.WriteLine($"C# 9 syntax: {sources.Length} source files, {syntaxErrors} errors. Unity API resolution requires the Editor.");
        var data=JsonSerializer.Deserialize<Catalog>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"BattleData.json")),Json);
        int failures=syntaxErrors;
        foreach(var name in Scenarios.Names)try{Scenarios.Run(name,data,s=>JsonSerializer.Deserialize<Snapshot>(JsonSerializer.Serialize(s,Json),Json));Console.WriteLine("PASS "+name);}catch(Exception e){Console.WriteLine("FAIL "+name+": "+e.Message);failures++;}
        if(args.Contains("--benchmark"))foreach(int count in new[]{50,100,200})Benchmark(data,count);
        Console.WriteLine($"{Scenarios.Names.Length-failures}/{Scenarios.Names.Length} scenarios passed.");return failures==0?0:1;
    }
    static void Benchmark(Catalog data,int count)
    {
        var b=new Battle(data);b.State.aiEnabled=false;
        for(int i=0;i<count;i++){int owner=i%2;var a=b.Spawn(owner,owner==0?"spearman":"raider",new Point(45+i%10*1.6f,owner==0?48+i/20*1.4f:78-i/20*1.4f));a.hp=100000;b.Issue(owner,a.id,Order.AttackMove,new Point(54,64));}
        b.UpdateFog();for(int i=0;i<20;i++){b.Step();b.Events.Clear();}
        var timings=new double[600];var watch=new Stopwatch();
        for(int i=0;i<timings.Length;i++){watch.Restart();b.Step();watch.Stop();timings[i]=watch.Elapsed.TotalMilliseconds;b.Events.Clear();}
        Array.Sort(timings);Console.WriteLine($"SIM ONLY {count} combat units: mean {timings.Average():F3} ms/tick; p95 {timings[(int)(timings.Length*.95)]:F3}; max {timings.Last():F3}. No rendering measured.");
    }
}
