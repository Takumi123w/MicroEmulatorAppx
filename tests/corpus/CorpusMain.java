// Runs every corpus program on the JVM. The C# interpreter must print exactly this output.
public class CorpusMain {
    public static void main(String[] args) {
        report("LangTests", new Runner() { public String run() { return LangTests.run(); } });
        report("StringTests", new Runner() { public String run() { return StringTests.run(); } });
        report("UtilTests", new Runner() { public String run() { return UtilTests.run(); } });
        report("IoTests", new Runner() { public String run() { return IoTests.run(); } });
        report("MathTests", new Runner() { public String run() { return MathTests.run(); } });
        report("GameTests", new Runner() { public String run() { return GameTests.run(); } });
        report("ThreadTests", new Runner() { public String run() { return ThreadTests.run(); } });
        report("LangApiTests", new Runner() { public String run() { return LangApiTests.run(); } });
        report("JavaLangFullTests", new Runner() { public String run() { return JavaLangFullTests.run(); } });
    }

    interface Runner { String run(); }

    static void report(String name, Runner r) {
        System.out.println("== " + name);
        try {
            System.out.println(r.run());
        } catch (Throwable t) {
            System.out.println("CRASH " + t);
        }
    }
}
