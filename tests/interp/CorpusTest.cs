// Runs every program in corpus.jar (built from tests/corpus) on the C# interpreter, one fresh VM each.
// The output must match `java CorpusMain` exactly; run-tests.sh diffs the two.
using System;
using System.IO;
using System.Text;
using MicroEmu.Interp;

class CorpusTest
{
    static readonly string[] Programs =
    {
        "LangTests", "StringTests", "UtilTests", "IoTests", "MathTests", "GameTests", "ThreadTests", "LangApiTests", "JavaLangFullTests",
    };

    // args: corpus.jar rt.jar (the runtime is merged into every table, as in the app)
    static void Main(string[] args)
    {
        string rtPath = args.Length > 1 ? args[1] : "rt.jar";
        JarClassLoader.RuntimeProvider = () => File.OpenRead(rtPath);
        var sb = new StringBuilder();
        using (var fs = File.OpenRead(args.Length > 0 ? args[0] : "corpus.jar"))
        {
            var table = JarClassLoader.Load(fs);
            foreach (string name in Programs)
            {
                sb.Append("== ").Append(name).Append('\n');
                try
                {
                    var vm = new Vm(table);
                    string result = (string)vm.InvokeStatic(name, "run", "()Ljava/lang/String;");
                    sb.Append(result).Append('\n');
                }
                catch (Exception e)
                {
                    sb.Append("CRASH ").Append(e.GetType().Name).Append(": ").Append(e.Message).Append('\n');
                }
            }
        }
        Console.Write(sb.ToString());
    }
}
