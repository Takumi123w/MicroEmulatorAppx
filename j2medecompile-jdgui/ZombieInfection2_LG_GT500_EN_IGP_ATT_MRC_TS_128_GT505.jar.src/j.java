import java.util.Random;
import javax.microedition.midlet.MIDlet;

public final class j {
  public static int a = 30000L;
  
  private static String b;
  
  public static String a;
  
  private static String c;
  
  private String d;
  
  private l a;
  
  public static long a;
  
  private int b;
  
  private static String e = "";
  
  public j(MIDlet paramMIDlet) {
    // Byte code:
    //   0: aload_0
    //   1: invokespecial <init> : ()V
    //   4: new java/lang/StringBuffer
    //   7: dup
    //   8: invokespecial <init> : ()V
    //   11: aload_1
    //   12: invokevirtual getClass : ()Ljava/lang/Class;
    //   15: invokevirtual getName : ()Ljava/lang/String;
    //   18: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   21: ldc '_MRC'
    //   23: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   26: invokevirtual toString : ()Ljava/lang/String;
    //   29: putstatic j.e : Ljava/lang/String;
    //   32: aload_0
    //   33: aload_1
    //   34: ldc 'MRC-XPlayerURL'
    //   36: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   39: putfield d : Ljava/lang/String;
    //   42: aload_1
    //   43: ldc 'GGI'
    //   45: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   48: putstatic j.c : Ljava/lang/String;
    //   51: aload_1
    //   52: ldc 'MRC-ACTIVATED'
    //   54: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   57: putstatic j.b : Ljava/lang/String;
    //   60: getstatic j.b : Ljava/lang/String;
    //   63: ifnonnull -> 75
    //   66: aload_1
    //   67: ldc 'MRC-Activated'
    //   69: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   72: putstatic j.b : Ljava/lang/String;
    //   75: aload_0
    //   76: getfield d : Ljava/lang/String;
    //   79: ifnull -> 122
    //   82: getstatic j.c : Ljava/lang/String;
    //   85: ifnull -> 122
    //   88: getstatic j.b : Ljava/lang/String;
    //   91: ifnull -> 122
    //   94: aload_0
    //   95: getfield d : Ljava/lang/String;
    //   98: invokevirtual length : ()I
    //   101: ifeq -> 122
    //   104: getstatic j.c : Ljava/lang/String;
    //   107: invokevirtual length : ()I
    //   110: ifeq -> 122
    //   113: getstatic j.b : Ljava/lang/String;
    //   116: invokevirtual length : ()I
    //   119: ifne -> 123
    //   122: return
    //   123: aload_0
    //   124: aload_0
    //   125: getfield d : Ljava/lang/String;
    //   128: invokevirtual trim : ()Ljava/lang/String;
    //   131: putfield d : Ljava/lang/String;
    //   134: getstatic j.c : Ljava/lang/String;
    //   137: invokevirtual trim : ()Ljava/lang/String;
    //   140: putstatic j.c : Ljava/lang/String;
    //   143: getstatic j.b : Ljava/lang/String;
    //   146: invokevirtual trim : ()Ljava/lang/String;
    //   149: putstatic j.b : Ljava/lang/String;
    //   152: aload_0
    //   153: new l
    //   156: dup
    //   157: invokespecial <init> : ()V
    //   160: putfield a : Ll;
    //   163: aload_1
    //   164: ldc 'CarrierDeviceId'
    //   166: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   169: putstatic l.c : Ljava/lang/String;
    //   172: getstatic l.c : Ljava/lang/String;
    //   175: ifnull -> 178
    //   178: aload_1
    //   179: ldc 'MRC-FORCE_CONTENTTYPE'
    //   181: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   184: putstatic j.a : Ljava/lang/String;
    //   187: getstatic j.a : Ljava/lang/String;
    //   190: ifnonnull -> 201
    //   193: ldc ''
    //   195: putstatic j.a : Ljava/lang/String;
    //   198: goto -> 210
    //   201: getstatic j.a : Ljava/lang/String;
    //   204: invokevirtual trim : ()Ljava/lang/String;
    //   207: putstatic j.a : Ljava/lang/String;
    //   210: return
  }
  
  public int a() {
    // Byte code:
    //   0: aload_0
    //   1: getfield a : Ll;
    //   4: invokevirtual a : ()Z
    //   7: ifeq -> 12
    //   10: iconst_m1
    //   11: ireturn
    //   12: aload_0
    //   13: getfield a : Ll;
    //   16: getfield a : Z
    //   19: ifeq -> 25
    //   22: bipush #-2
    //   24: ireturn
    //   25: aload_0
    //   26: getfield b : I
    //   29: ireturn
  }
  
  public void a() {
    // Byte code:
    //   0: lconst_0
    //   1: putstatic j.a : J
    //   4: aload_0
    //   5: getfield a : Ll;
    //   8: invokevirtual a : ()V
    //   11: return
  }
  
  public void b() {
    // Byte code:
    //   0: lconst_0
    //   1: putstatic j.a : J
    //   4: aload_0
    //   5: getfield a : Ll;
    //   8: invokevirtual b : ()V
    //   11: return
  }
  
  private String a(String paramString) {
    byte[] arrayOfByte1 = paramString.getBytes();
    byte b1 = 0;
    byte b2 = 0;
    byte b3 = 8;
    int i = paramString.length() * 8 / 6;
    if (paramString.length() * 8 % 6 != 0) {
      i += 2;
    } else {
      i++;
    } 
    byte[] arrayOfByte2 = new byte[i];
    for (byte b4 = 0; b4 < i; b4++)
      arrayOfByte2[b4] = 0; 
    while (b2 < paramString.length()) {
      byte b = (byte)(arrayOfByte1[b2] & Byte.MAX_VALUE);
      b = (byte)(b >> 8 - b3);
      if (b3 < 6) {
        if (++b2 < paramString.length()) {
          b = (byte)(b | arrayOfByte1[b2] << b3);
          b3 += 2;
        } 
      } else {
        b3 -= 6;
      } 
      b = (byte)(b & 0x3F);
      arrayOfByte2[b1] = a(b);
      b1++;
    } 
    return new String(arrayOfByte2, 0, b1);
  }
  
  private byte a(byte paramByte) {
    return (paramByte < 26) ? (byte)(paramByte + 97) : ((paramByte < 52) ? (byte)(paramByte + 39) : ((paramByte < 62) ? (byte)(paramByte - 4) : ((paramByte == 62) ? 95 : 45)));
  }
  
  private String b(String paramString) {
    if (paramString == null)
      return null; 
    byte[] arrayOfByte1 = paramString.getBytes();
    byte b1 = 0;
    byte b2 = 0;
    byte b3 = 8;
    int i = paramString.length() * 6 / 8 + 1;
    byte[] arrayOfByte2 = new byte[i];
    for (byte b4 = 0; b4 < i; b4++)
      arrayOfByte2[b4] = 0; 
    for (b1 = 0; b1 < paramString.length(); b1++) {
      byte b = b(arrayOfByte1[b1]);
      arrayOfByte2[b2] = (byte)(arrayOfByte2[b2] | b << 8 - b3);
      if (b3 > 6) {
        b3 -= 6;
      } else if (b2 < i - 2) {
        arrayOfByte2[++b2] = (byte)(arrayOfByte2[++b2] | b >> b3);
        b3 += 2;
      } 
    } 
    String str = new String(arrayOfByte2, 0, i);
    return str.trim();
  }
  
  private byte b(byte paramByte) {
    return (paramByte == 45) ? 63 : ((paramByte == 95) ? 62 : ((paramByte < 58) ? (byte)(paramByte + 4) : ((paramByte < 91) ? (byte)(paramByte - 39) : (byte)(paramByte - 97))));
  }
  
  private String a(String paramString, int paramInt) {
    int i = 0;
    int k = paramInt;
    int m = paramString.indexOf('|', i + 1);
    while (paramInt > 0) {
      if (i == -1)
        return null; 
      i = m;
      m = paramString.indexOf('|', i + 1);
      paramInt--;
    } 
    if (i == -1)
      return null; 
    if (m == -1)
      m = paramString.length(); 
    if (k > 0)
      i++; 
    if (i == m)
      return ""; 
    if (i > m)
      return null; 
    try {
      char[] arrayOfChar = new char[m - i];
      paramString.getChars(i, m, arrayOfChar, 0);
      return new String(arrayOfChar);
    } catch (IndexOutOfBoundsException indexOutOfBoundsException) {
      return null;
    } 
  }
  
  private void a(String paramString1, String paramString2) {
    if (paramString1 != null) {
      Random random = new Random(Long.parseLong(paramString2));
      String str = a(Integer.toHexString(random.nextInt()) + "|SubExp|" + paramString1 + "|" + paramString2 + "|GL7x|");
      GloftZOM2.a(e, str);
    } else {
      GloftZOM2.a(e);
    } 
  }
  
  public boolean a() {
    // Byte code:
    //   0: aload_0
    //   1: getfield d : Ljava/lang/String;
    //   4: ifnull -> 30
    //   7: getstatic j.c : Ljava/lang/String;
    //   10: ifnull -> 30
    //   13: getstatic j.b : Ljava/lang/String;
    //   16: ifnull -> 30
    //   19: getstatic j.b : Ljava/lang/String;
    //   22: ldc '0'
    //   24: invokevirtual equals : (Ljava/lang/Object;)Z
    //   27: ifeq -> 32
    //   30: iconst_1
    //   31: ireturn
    //   32: aload_0
    //   33: getstatic j.e : Ljava/lang/String;
    //   36: invokestatic a : (Ljava/lang/String;)Ljava/lang/String;
    //   39: invokespecial b : (Ljava/lang/String;)Ljava/lang/String;
    //   42: astore_1
    //   43: aload_1
    //   44: ifnull -> 167
    //   47: aload_0
    //   48: aload_1
    //   49: iconst_1
    //   50: invokespecial a : (Ljava/lang/String;I)Ljava/lang/String;
    //   53: astore_2
    //   54: aload_0
    //   55: aload_1
    //   56: iconst_2
    //   57: invokespecial a : (Ljava/lang/String;I)Ljava/lang/String;
    //   60: astore_3
    //   61: aload_0
    //   62: aload_1
    //   63: iconst_3
    //   64: invokespecial a : (Ljava/lang/String;I)Ljava/lang/String;
    //   67: astore #4
    //   69: aload_0
    //   70: aload_1
    //   71: iconst_4
    //   72: invokespecial a : (Ljava/lang/String;I)Ljava/lang/String;
    //   75: astore #5
    //   77: aload_2
    //   78: ldc 'SubExp'
    //   80: invokevirtual compareTo : (Ljava/lang/String;)I
    //   83: ifne -> 165
    //   86: aload_3
    //   87: ldc ''
    //   89: if_acmpeq -> 165
    //   92: aload #4
    //   94: ldc ''
    //   96: if_acmpeq -> 165
    //   99: aload #5
    //   101: ldc 'GL7x'
    //   103: invokevirtual compareTo : (Ljava/lang/String;)I
    //   106: ifne -> 165
    //   109: aload_3
    //   110: invokestatic parseLong : (Ljava/lang/String;)J
    //   113: lstore #6
    //   115: aload #4
    //   117: invokestatic parseLong : (Ljava/lang/String;)J
    //   120: lstore #8
    //   122: new java/util/Date
    //   125: dup
    //   126: invokespecial <init> : ()V
    //   129: astore #10
    //   131: aload #10
    //   133: invokevirtual getTime : ()J
    //   136: ldc2_w 1000
    //   139: ldiv
    //   140: lstore #11
    //   142: lload #11
    //   144: lload #8
    //   146: lload #6
    //   148: ladd
    //   149: lcmp
    //   150: ifgt -> 161
    //   153: lload #11
    //   155: lload #8
    //   157: lcmp
    //   158: ifge -> 163
    //   161: iconst_0
    //   162: ireturn
    //   163: iconst_1
    //   164: ireturn
    //   165: iconst_0
    //   166: ireturn
    //   167: iconst_0
    //   168: ireturn
  }
  
  public void c() {
    // Byte code:
    //   0: aload_0
    //   1: getfield a : Ll;
    //   4: invokevirtual a : ()V
    //   7: new java/lang/StringBuffer
    //   10: dup
    //   11: invokespecial <init> : ()V
    //   14: ldc 'f|40|i|'
    //   16: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   19: getstatic j.c : Ljava/lang/String;
    //   22: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   25: ldc '|u|'
    //   27: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   30: getstatic l.c : Ljava/lang/String;
    //   33: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   36: ldc '|'
    //   38: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   41: invokevirtual toString : ()Ljava/lang/String;
    //   44: astore_1
    //   45: aload_0
    //   46: aload_1
    //   47: invokespecial a : (Ljava/lang/String;)Ljava/lang/String;
    //   50: astore_2
    //   51: aload_2
    //   52: astore_1
    //   53: aload_0
    //   54: bipush #-100
    //   56: putfield b : I
    //   59: invokestatic currentTimeMillis : ()J
    //   62: putstatic j.a : J
    //   65: aload_0
    //   66: getfield a : Ll;
    //   69: aload_0
    //   70: getfield d : Ljava/lang/String;
    //   73: aload_1
    //   74: invokevirtual a : (Ljava/lang/String;Ljava/lang/String;)V
    //   77: return
  }
  
  public boolean b() {
    // Byte code:
    //   0: aload_0
    //   1: getfield a : Ll;
    //   4: invokevirtual a : ()Z
    //   7: ifeq -> 39
    //   10: invokestatic currentTimeMillis : ()J
    //   13: getstatic j.a : J
    //   16: lsub
    //   17: getstatic j.a : I
    //   20: i2l
    //   21: lcmp
    //   22: ifle -> 37
    //   25: aload_0
    //   26: invokevirtual a : ()V
    //   29: aload_0
    //   30: bipush #-2
    //   32: putfield b : I
    //   35: iconst_1
    //   36: ireturn
    //   37: iconst_0
    //   38: ireturn
    //   39: aload_0
    //   40: getfield a : Ll;
    //   43: getfield a : Z
    //   46: ifeq -> 51
    //   49: iconst_1
    //   50: ireturn
    //   51: aload_0
    //   52: getfield a : Ll;
    //   55: getfield a : Ljava/lang/String;
    //   58: ifnull -> 278
    //   61: aload_0
    //   62: getfield a : Ll;
    //   65: getfield a : Ljava/lang/String;
    //   68: ldc ''
    //   70: if_acmpeq -> 278
    //   73: aload_0
    //   74: getfield a : Ll;
    //   77: getfield a : Ljava/lang/String;
    //   80: ldc '|'
    //   82: invokevirtual indexOf : (Ljava/lang/String;)I
    //   85: iconst_m1
    //   86: if_icmpne -> 107
    //   89: aload_0
    //   90: getfield a : Ll;
    //   93: aload_0
    //   94: aload_0
    //   95: getfield a : Ll;
    //   98: getfield a : Ljava/lang/String;
    //   101: invokespecial b : (Ljava/lang/String;)Ljava/lang/String;
    //   104: putfield a : Ljava/lang/String;
    //   107: aload_0
    //   108: aload_0
    //   109: getfield a : Ll;
    //   112: getfield a : Ljava/lang/String;
    //   115: iconst_1
    //   116: invokespecial a : (Ljava/lang/String;I)Ljava/lang/String;
    //   119: astore_1
    //   120: aload_1
    //   121: invokestatic parseInt : (Ljava/lang/String;)I
    //   124: bipush #40
    //   126: if_icmpeq -> 137
    //   129: aload_0
    //   130: bipush #40
    //   132: putfield b : I
    //   135: iconst_1
    //   136: ireturn
    //   137: aload_0
    //   138: aload_0
    //   139: getfield a : Ll;
    //   142: getfield a : Ljava/lang/String;
    //   145: iconst_3
    //   146: invokespecial a : (Ljava/lang/String;I)Ljava/lang/String;
    //   149: astore_1
    //   150: aload_1
    //   151: ldc 'e'
    //   153: invokevirtual compareTo : (Ljava/lang/String;)I
    //   156: ifne -> 182
    //   159: aload_0
    //   160: aload_0
    //   161: getfield a : Ll;
    //   164: getfield a : Ljava/lang/String;
    //   167: iconst_4
    //   168: invokespecial a : (Ljava/lang/String;I)Ljava/lang/String;
    //   171: astore_1
    //   172: aload_0
    //   173: aload_1
    //   174: invokestatic parseInt : (Ljava/lang/String;)I
    //   177: putfield b : I
    //   180: iconst_1
    //   181: ireturn
    //   182: goto -> 194
    //   185: astore_2
    //   186: aload_0
    //   187: bipush #40
    //   189: putfield b : I
    //   192: iconst_1
    //   193: ireturn
    //   194: aload_1
    //   195: ldc 's'
    //   197: invokevirtual compareTo : (Ljava/lang/String;)I
    //   200: ifne -> 278
    //   203: aload_0
    //   204: iconst_0
    //   205: putfield b : I
    //   208: aload_0
    //   209: aload_0
    //   210: getfield a : Ll;
    //   213: getfield a : Ljava/lang/String;
    //   216: iconst_4
    //   217: invokespecial a : (Ljava/lang/String;I)Ljava/lang/String;
    //   220: astore_2
    //   221: aload_2
    //   222: invokevirtual trim : ()Ljava/lang/String;
    //   225: astore_2
    //   226: aload_2
    //   227: ldc '0'
    //   229: invokevirtual compareTo : (Ljava/lang/String;)I
    //   232: ifne -> 244
    //   235: aload_0
    //   236: aconst_null
    //   237: aconst_null
    //   238: invokespecial a : (Ljava/lang/String;Ljava/lang/String;)V
    //   241: goto -> 276
    //   244: new java/util/Date
    //   247: dup
    //   248: invokespecial <init> : ()V
    //   251: astore_3
    //   252: aload_3
    //   253: invokevirtual getTime : ()J
    //   256: ldc2_w 1000
    //   259: ldiv
    //   260: lstore #4
    //   262: lload #4
    //   264: invokestatic toString : (J)Ljava/lang/String;
    //   267: astore #6
    //   269: aload_0
    //   270: aload_2
    //   271: aload #6
    //   273: invokespecial a : (Ljava/lang/String;Ljava/lang/String;)V
    //   276: iconst_1
    //   277: ireturn
    //   278: aload_0
    //   279: bipush #40
    //   281: putfield b : I
    //   284: iconst_1
    //   285: ireturn
    // Exception table:
    //   from	to	target	type
    //   120	136	185	java/lang/NumberFormatException
    //   137	181	185	java/lang/NumberFormatException
  }
}


/* Location:              /home/takurukagami/Downloads/ZombieInfection2_LG_GT500_EN_IGP_ATT_MRC_TS_128_GT505.jar!/j.class
 * Java compiler version: 1 (45.3)
 * JD-Core Version:       1.1.3
 */