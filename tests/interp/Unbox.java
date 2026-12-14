// An interpreted java.lang.Number-style object: the host bridges must unbox it through its
// xxxValue() methods instead of casting the JObject to a primitive.
public class Unbox {
    public int intValue() { return -9; }
    public long longValue() { return 12345678901L; }
    public float floatValue() { return 1.5f; }
    public double doubleValue() { return 2.5; }
}
