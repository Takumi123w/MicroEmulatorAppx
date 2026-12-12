// java.lang.String, StringBuffer, the wrapper classes and Character as CLDC games use them.
public class StringTests {
    public static String run() {
        StringBuffer out = new StringBuffer();
        String s = "Hello, World";
        out.append(s.length()).append(' ').append(s.charAt(4)).append(' ')
           .append(s.substring(7)).append('|').append(s.substring(0, 5)).append('|')
           .append(s.indexOf('o')).append(' ').append(s.indexOf('o', 5)).append(' ')
           .append(s.indexOf("World")).append(' ').append(s.indexOf("zzz")).append(' ')
           .append(s.lastIndexOf('o')).append(' ').append(s.lastIndexOf("l")).append('\n');
        out.append(s.startsWith("Hell")).append(s.startsWith("ell", 1)).append(s.endsWith("ld"))
           .append(s.equals("Hello, World")).append(s.equalsIgnoreCase("hello, world"))
           .append(s.compareTo("Hello")).append(' ').append("a".compareTo("b")).append('\n');
        out.append("[" + "  pad me \t".trim() + "]").append(s.toUpperCase()).append(' ')
           .append(s.toLowerCase()).append(' ').append(s.replace('l', 'L')).append(' ')
           .append("ab".concat("cd")).append(' ').append("x".length()).append(' ')
           .append("".length()).append(' ').append(s.hashCode()).append(' ')
           .append("".hashCode()).append('\n');
        char[] chars = s.toCharArray();
        out.append(chars.length).append(' ').append(chars[0]).append(' ')
           .append(new String(chars, 7, 5)).append(' ').append(String.valueOf(chars, 0, 2)).append(' ')
           .append(new String(chars)).append('\n');

        // valueOf and the number formats used in HUD text.
        out.append(String.valueOf(42)).append(' ').append(String.valueOf(-7L)).append(' ')
           .append(String.valueOf(true)).append(' ').append(String.valueOf('z')).append(' ')
           .append(String.valueOf(1.5)).append(' ').append(String.valueOf(100.0f)).append(' ')
           .append(String.valueOf((Object) null)).append('\n');
        out.append(Integer.toString(255)).append(' ').append(Integer.toHexString(-1)).append(' ')
           .append(Integer.toBinaryString(10)).append(' ').append(Integer.toOctalString(64)).append(' ')
           .append(Integer.parseInt("-123")).append(' ').append(Integer.parseInt("ff", 16)).append(' ')
           .append(Integer.parseInt("+5")).append(' ').append(Integer.valueOf("77").intValue() + 1).append(' ')
           .append(Integer.MIN_VALUE).append(' ').append(Long.parseLong("9000000000")).append(' ')
           .append(Long.MAX_VALUE).append('\n');
        out.append(Double.toString(1.0)).append(' ').append(Double.toString(1.5e10)).append(' ')
           .append(Double.toString(1.0e-5)).append(' ').append(Double.toString(123456789.125)).append(' ')
           .append(Double.toString(-0.0)).append(' ').append(Double.toString(1.0 / 3)).append(' ')
           .append(Double.parseDouble("2.5e3")).append(' ').append(Double.parseDouble("0.75")).append(' ')
           .append(Float.toString(3.3f)).append(' ').append(Double.NaN).append(' ')
           .append(Double.isNaN(0.0 / 0.0)).append('\n');
        // Parse errors come back as NumberFormatException.
        try {
            Integer.parseInt("12x");
            out.append("noerr");
        } catch (NumberFormatException e) {
            out.append("nfe");
        }
        out.append(' ');

        // Parsing edge cases: signs, whitespace, overflow and radix limits.
        String[] inputs = { "+7", "-0", " 5", "5 ", "2147483647", "2147483648", "-2147483648", "", "-", "0x1F" };
        for (int i = 0; i < inputs.length; i++) {
            try {
                out.append(Integer.parseInt(inputs[i])).append(' ');
            } catch (NumberFormatException e) {
                out.append("NFE ");
            }
        }
        out.append(Long.parseLong("-9223372036854775808")).append(' ').append(Integer.parseInt("zz", 36)).append('\n');

        // Character helpers.
        out.append(Character.isDigit('7')).append(Character.isLetter('x')).append(Character.isWhitespace(' '))
           .append(Character.isUpperCase('a')).append(Character.isLowerCase('a')).append(' ')
           .append(Character.toUpperCase('q')).append(Character.toLowerCase('Q')).append(' ')
           .append(Character.digit('f', 16)).append(' ').append(Character.forDigit(11, 16)).append('\n');

        // StringBuffer editing.
        StringBuffer sb = new StringBuffer("abc");
        sb.append(1).append('-').append(2L).append(true).append(1.5).append((Object) "obj")
          .append(new char[] { 'x', 'y' });
        out.append(sb.toString()).append(' ').append(sb.length()).append('\n');
        sb.insert(0, "<<").insert(2, 9).append(">>");
        sb.setCharAt(0, '[');
        sb.delete(3, 6);
        sb.reverse();
        out.append(sb.toString()).append(' ').append(sb.charAt(1)).append(' ').append(sb.toString().indexOf("c")).append('\n');
        sb.setLength(3);
        out.append(sb).append('|').append(new StringBuffer().append("q").length()).append('\n');

        // Concatenation through += and string switch-like comparisons.
        String acc = "";
        for (int i = 0; i < 4; i++) acc += (char) ('a' + i);
        out.append(acc).append(' ').append(acc.equals(acc.intern())).append(' ').append("x".equals(null)).append('\n');
        return out.toString();
    }
}
