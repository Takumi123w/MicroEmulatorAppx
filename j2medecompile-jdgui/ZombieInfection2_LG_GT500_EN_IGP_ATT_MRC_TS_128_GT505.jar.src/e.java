import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.Image;
import javax.microedition.media.Player;

class e implements Runnable {
  int a;
  
  int b;
  
  int c;
  
  d a;
  
  private int e;
  
  private int f;
  
  public int d;
  
  private int g;
  
  private boolean a;
  
  private static int h = true;
  
  private int i;
  
  private static int j = -1;
  
  private static final int k = true;
  
  private static int l;
  
  private static int m;
  
  private static boolean b;
  
  private static byte[][] a;
  
  private static int[] a;
  
  private static boolean c = false;
  
  private static Player[] a;
  
  private static int[] b;
  
  private static int[] c;
  
  private static int[] d;
  
  private static int[] e;
  
  private static int[] f;
  
  private static Thread a;
  
  private static e a;
  
  private static int[] g;
  
  private static int[] h;
  
  private static int[] i;
  
  private static boolean d;
  
  private static int[] j;
  
  private static short[] a = new short[] { 
      -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, 
      -1, -1, 2, 4, 6, 8 };
  
  private static short[] b = new short[] { 
      7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 
      19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 
      50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 
      130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 
      337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 
      876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 
      2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 
      5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 
      15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, Short.MAX_VALUE };
  
  private static boolean e = false;
  
  private static int n = 4;
  
  private static int o = -1;
  
  private static int p = -1;
  
  private static int q = 0;
  
  private static final int r = 6;
  
  private static int[] k;
  
  private static int[][] a;
  
  private static byte[][][] a;
  
  private static Image[][] a;
  
  private static Graphics[][] a;
  
  private static int[][][] a;
  
  private static int s;
  
  private static d[] a;
  
  e() {
    d();
  }
  
  private void d() {
    this.a = false;
    this.b = false;
    this.e = j;
    this.f = false;
    this.a = null;
    this.c = false;
    this.d = false;
    this.g = true;
    this.i = -1;
    this.a = true;
  }
  
  final void a(int paramInt1, int paramInt2) {
    this.a = paramInt1;
    this.b = paramInt2;
  }
  
  final d a() {
    return (d)this.a;
  }
  
  void a(d paramd) {
    this.a = (d[])paramd;
    if (paramd != null) {
      b(j, -1);
      return;
    } 
    this.e = j;
  }
  
  void b(int paramInt1, int paramInt2) {
    if (this.a != null || paramInt1 != this.e) {
      this.e = paramInt1;
      a(0);
      this.g = paramInt2 - 1;
      this.a = false;
    } 
  }
  
  final int a() {
    return this.e;
  }
  
  final int a(int paramInt) {
    if (this.e)
      return -1; 
    int i = d();
    while (paramInt > i)
      paramInt -= i; 
    this.f = paramInt;
    this.d = false;
    return paramInt;
  }
  
  final int b() {
    return this.f;
  }
  
  final int c() {
    return (this.a == null || this.e == j) ? -1 : this.a.j(this.e, this.f);
  }
  
  final int d() {
    return this.e ? this.a.a(this.e) : -1;
  }
  
  private int e() {
    return this.e ? (this.a.a(this.e, this.f) * h) : 0;
  }
  
  final boolean a() {
    return this.e ? true : ((this.g < null) ? false : this.a);
  }
  
  void a() {
    if (this.e)
      return; 
    if (this.i != -1) {
      int i = this.a.i();
      this.a.f(this.i);
      this.a.a((Graphics)f.a, this.e, this.f, this.a, this.b, 0, 0, 0);
      this.a.f(i);
      return;
    } 
    this.a.a((Graphics)f.a, this.e, this.f, this.a, this.b, 0, 0, 0);
  }
  
  void a(int paramInt) {
    if (this.a != null || this.e)
      return; 
    int i;
    if ((i = e()) == 0)
      return; 
    while (this.d >= i) {
      this.d -= i;
      if (this.f < this.a.a(this.e) - 1) {
        this.f++;
      } else {
        if (this.g == null) {
          this.a = true;
          break;
        } 
        if (this.g > null)
          this.g--; 
        this.f = false;
      } 
      if ((i = e()) == 0)
        break; 
    } 
    this.d += paramInt;
  }
  
  final void b(int paramInt) {}
  
  private static final int i(int paramInt) {
    while (paramInt >= 7)
      paramInt -= 7; 
    while (paramInt < 0)
      paramInt += 7; 
    return paramInt;
  }
  
  private static final int a(int paramInt1, int paramInt2) {
    return paramInt1 * 7 * 5 + paramInt2 * 5;
  }
  
  private static void a(int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6) {
    if (b == null)
      return; 
    int i = h[paramInt1];
    int j = i[paramInt1];
    i = i(i + j);
    for (byte b = 0; b < j; b++) {
      int m = i(i - b - 1);
      m = a(paramInt1, m);
      if (g[m] == paramInt2 && ((paramInt2 != 3 && paramInt2 != 1) || g[m + 2] >= paramInt4))
        g[m] = 0; 
    } 
    int k = a(paramInt1, i);
    g[k] = paramInt2;
    g[k + 1] = paramInt3;
    g[k + 2] = paramInt4;
    g[k + 3] = paramInt5;
    g[k + 4] = paramInt6;
    i[paramInt1] = i[paramInt1] + 1;
  }
  
  private static void b(int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6) {
    a(paramInt1, paramInt2, paramInt3, paramInt4, paramInt5, paramInt6);
  }
  
  private static final void c(int paramInt1, int paramInt2) {
    b(paramInt1, paramInt2, -1, -1, -1, -1);
  }
  
  private static void a(int paramInt, int[] paramArrayOfint) {
    paramArrayOfint[5] = i[paramInt];
    if (i[paramInt] > 0) {
      int i = a(paramInt, h[paramInt]);
      System.arraycopy(g, i, paramArrayOfint, 0, 5);
      h[paramInt] = i(h[paramInt] + 1);
      i[paramInt] = i[paramInt] - 1;
    } 
  }
  
  static void c(int paramInt) {
    a = (d[])new Player[k];
    b = (short[])new int[k];
    c = new int[k];
    d = new int[k];
    e = new int[k];
    f = new int[k];
    g = new int[k * 7 * 5];
    h = new int[k];
    i = new int[k];
    j = new int[6];
    for (byte b = 0; b < k; b++) {
      b[b] = -1;
      h[b] = 0;
      i[b] = 0;
    } 
    a = (d[])new byte[m = paramInt][];
    a = (d[])new int[m];
    l = 100;
    b = true;
    a = (d[])new e();
    (a = (d[])new Thread((Runnable)a)).start();
  }
  
  static final void a(String paramString, int paramInt) {
    boolean bool = false;
    paramInt = paramInt;
    String str = paramString;
    if (b != null && paramInt >= 0) {
      f.a(str);
      boolean bool1 = false;
      int i = paramInt;
      int[] arrayOfInt = f.d;
      byte[] arrayOfByte2 = f.a(paramInt);
      byte[] arrayOfByte1 = arrayOfByte2;
      if (b != null) {
        if (arrayOfByte1 == null || arrayOfByte1.length <= 0)
          return; 
        a[i] = (d)arrayOfByte1;
        a[i] = (d)arrayOfInt;
      } 
    } 
  }
  
  static boolean a(int paramInt) {
    return (a != null && paramInt < a.length && a[paramInt] != null);
  }
  
  static void a(int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5) {
    if (paramInt2 < 0)
      return; 
    b(paramInt1, 3, paramInt2, 0, 100, paramInt3);
  }
  
  static final void d(int paramInt) {
    c(paramInt, 4);
  }
  
  static final void e(int paramInt) {
    c(0, 5);
  }
  
  static final void f(int paramInt) {
    c(0, 6);
  }
  
  private static void b(int paramInt1, int paramInt2, int paramInt3) {
    // Byte code:
    //   0: getstatic e.d : [I
    //   3: iload_0
    //   4: iaload
    //   5: iconst_2
    //   6: if_icmpne -> 19
    //   9: getstatic e.c : [I
    //   12: iload_0
    //   13: iaload
    //   14: iload_2
    //   15: if_icmpge -> 19
    //   18: return
    //   19: getstatic e.b : [I
    //   22: iload_0
    //   23: iaload
    //   24: iload_1
    //   25: if_icmpne -> 37
    //   28: getstatic e.d : [I
    //   31: iload_0
    //   32: iaload
    //   33: ifeq -> 37
    //   36: return
    //   37: iload_0
    //   38: invokestatic j : (I)V
    //   41: getstatic e.a : [Ljavax/microedition/media/Player;
    //   44: iload_0
    //   45: aaload
    //   46: ifnonnull -> 86
    //   49: getstatic e.a : [[B
    //   52: iload_1
    //   53: aaload
    //   54: ifnonnull -> 58
    //   57: return
    //   58: getstatic e.a : [Ljavax/microedition/media/Player;
    //   61: iload_0
    //   62: new java/io/ByteArrayInputStream
    //   65: dup
    //   66: getstatic e.a : [[B
    //   69: iload_1
    //   70: aaload
    //   71: invokespecial <init> : ([B)V
    //   74: getstatic e.a : [I
    //   77: iload_1
    //   78: iaload
    //   79: invokestatic a : (I)Ljava/lang/String;
    //   82: invokestatic createPlayer : (Ljava/io/InputStream;Ljava/lang/String;)Ljavax/microedition/media/Player;
    //   85: aastore
    //   86: getstatic e.a : [Ljavax/microedition/media/Player;
    //   89: iload_0
    //   90: aaload
    //   91: ifnonnull -> 95
    //   94: return
    //   95: getstatic e.a : [Ljavax/microedition/media/Player;
    //   98: iload_0
    //   99: aaload
    //   100: invokeinterface realize : ()V
    //   105: getstatic e.a : [Ljavax/microedition/media/Player;
    //   108: iload_0
    //   109: aaload
    //   110: invokeinterface prefetch : ()V
    //   115: getstatic e.d : [I
    //   118: iload_0
    //   119: iconst_1
    //   120: iastore
    //   121: getstatic e.b : [I
    //   124: iload_0
    //   125: iload_1
    //   126: iastore
    //   127: return
  }
  
  static void g(int paramInt) {
    if (b == null)
      return; 
    l = 80;
  }
  
  static void b() {
    if (a != null && !a.isAlive())
      a.start(); 
  }
  
  private static void e() {
    // Byte code:
    //   0: getstatic e.b : Z
    //   3: ifne -> 7
    //   6: return
    //   7: getstatic e.d : Z
    //   10: ifeq -> 14
    //   13: return
    //   14: iconst_1
    //   15: putstatic e.d : Z
    //   18: iconst_0
    //   19: istore_0
    //   20: iload_0
    //   21: getstatic e.k : I
    //   24: if_icmpge -> 424
    //   27: iload_0
    //   28: getstatic e.j : [I
    //   31: astore_2
    //   32: dup
    //   33: istore_1
    //   34: aload_2
    //   35: invokestatic a : (I[I)V
    //   38: getstatic e.j : [I
    //   41: iconst_5
    //   42: iaload
    //   43: ifle -> 418
    //   46: getstatic e.d : [I
    //   49: iload_0
    //   50: iaload
    //   51: iconst_2
    //   52: if_icmpne -> 76
    //   55: iload_0
    //   56: invokestatic b : (I)Z
    //   59: istore_1
    //   60: goto -> 66
    //   63: pop
    //   64: iconst_0
    //   65: istore_1
    //   66: iload_1
    //   67: ifne -> 76
    //   70: getstatic e.d : [I
    //   73: iload_0
    //   74: iconst_1
    //   75: iastore
    //   76: getstatic e.j : [I
    //   79: iconst_5
    //   80: iaload
    //   81: ifle -> 418
    //   84: getstatic e.j : [I
    //   87: iconst_0
    //   88: iaload
    //   89: tableswitch default -> 400, 1 -> 128, 2 -> 145, 3 -> 152, 4 -> 294, 5 -> 327, 6 -> 365
    //   128: iload_0
    //   129: getstatic e.j : [I
    //   132: iconst_1
    //   133: iaload
    //   134: getstatic e.j : [I
    //   137: iconst_2
    //   138: iaload
    //   139: invokestatic b : (III)V
    //   142: goto -> 404
    //   145: iload_0
    //   146: invokestatic j : (I)V
    //   149: goto -> 404
    //   152: iload_0
    //   153: getstatic e.j : [I
    //   156: iconst_1
    //   157: iaload
    //   158: getstatic e.j : [I
    //   161: iconst_2
    //   162: iaload
    //   163: getstatic e.j : [I
    //   166: iconst_4
    //   167: iaload
    //   168: getstatic e.j : [I
    //   171: iconst_3
    //   172: iaload
    //   173: istore #5
    //   175: istore #4
    //   177: istore_3
    //   178: istore_2
    //   179: istore_1
    //   180: getstatic f.a : Z
    //   183: ifne -> 291
    //   186: iload_1
    //   187: iload_2
    //   188: iload_3
    //   189: invokestatic b : (III)V
    //   192: getstatic f.a : Z
    //   195: ifne -> 291
    //   198: getstatic e.d : [I
    //   201: iload_1
    //   202: iaload
    //   203: iconst_1
    //   204: if_icmpne -> 215
    //   207: getstatic e.a : [Ljavax/microedition/media/Player;
    //   210: iload_1
    //   211: aaload
    //   212: ifnonnull -> 218
    //   215: goto -> 400
    //   218: iload #4
    //   220: ifne -> 237
    //   223: getstatic e.a : [Ljavax/microedition/media/Player;
    //   226: iload_1
    //   227: aaload
    //   228: iconst_m1
    //   229: invokeinterface setLoopCount : (I)V
    //   234: goto -> 249
    //   237: getstatic e.a : [Ljavax/microedition/media/Player;
    //   240: iload_1
    //   241: aaload
    //   242: iload #4
    //   244: invokeinterface setLoopCount : (I)V
    //   249: getstatic e.a : [Ljavax/microedition/media/Player;
    //   252: iload_1
    //   253: aaload
    //   254: invokeinterface start : ()V
    //   259: getstatic e.d : [I
    //   262: iload_1
    //   263: iconst_2
    //   264: iastore
    //   265: getstatic e.e : [I
    //   268: iload_1
    //   269: iload #5
    //   271: iastore
    //   272: getstatic e.f : [I
    //   275: iload_1
    //   276: iload #4
    //   278: iastore
    //   279: getstatic e.c : [I
    //   282: iload_1
    //   283: iload_3
    //   284: iastore
    //   285: getstatic e.b : [I
    //   288: iload_1
    //   289: iload_2
    //   290: iastore
    //   291: goto -> 404
    //   294: iload_0
    //   295: istore_1
    //   296: getstatic e.a : [Ljavax/microedition/media/Player;
    //   299: iload_1
    //   300: aaload
    //   301: ifnull -> 324
    //   304: getstatic e.a : [Ljavax/microedition/media/Player;
    //   307: iload_1
    //   308: aaload
    //   309: invokeinterface stop : ()V
    //   314: getstatic e.d : [I
    //   317: iload_1
    //   318: iconst_1
    //   319: iastore
    //   320: iload_1
    //   321: invokestatic j : (I)V
    //   324: goto -> 404
    //   327: iload_0
    //   328: istore_1
    //   329: getstatic e.d : [I
    //   332: iload_1
    //   333: iaload
    //   334: iconst_2
    //   335: if_icmpne -> 362
    //   338: getstatic e.a : [Ljavax/microedition/media/Player;
    //   341: iload_1
    //   342: aaload
    //   343: ifnull -> 362
    //   346: getstatic e.a : [Ljavax/microedition/media/Player;
    //   349: iload_1
    //   350: aaload
    //   351: invokeinterface stop : ()V
    //   356: getstatic e.d : [I
    //   359: iload_1
    //   360: iconst_3
    //   361: iastore
    //   362: goto -> 404
    //   365: iload_0
    //   366: istore_1
    //   367: getstatic e.d : [I
    //   370: iload_1
    //   371: iaload
    //   372: iconst_3
    //   373: if_icmpne -> 400
    //   376: getstatic e.a : [Ljavax/microedition/media/Player;
    //   379: iload_1
    //   380: aaload
    //   381: ifnull -> 400
    //   384: getstatic e.a : [Ljavax/microedition/media/Player;
    //   387: iload_1
    //   388: aaload
    //   389: invokeinterface start : ()V
    //   394: getstatic e.d : [I
    //   397: iload_1
    //   398: iconst_2
    //   399: iastore
    //   400: goto -> 404
    //   403: pop
    //   404: iload_0
    //   405: getstatic e.j : [I
    //   408: astore_2
    //   409: dup
    //   410: istore_1
    //   411: aload_2
    //   412: invokestatic a : (I[I)V
    //   415: goto -> 76
    //   418: iinc #0, 1
    //   421: goto -> 20
    //   424: iconst_0
    //   425: putstatic e.d : Z
    //   428: return
    // Exception table:
    //   from	to	target	type
    //   55	60	63	java/lang/Exception
    //   84	400	403	java/lang/Exception
  }
  
  public void run() {
    while (a != null) {
      e();
      try {
        Thread.sleep(66L);
      } catch (Exception exception) {}
    } 
  }
  
  protected static boolean b(int paramInt) {
    return (b == null) ? false : ((paramInt >= k || a[paramInt] == null) ? false : (!(a[paramInt].getState() != 400)));
  }
  
  private static void j(int paramInt) {
    // Byte code:
    //   0: getstatic e.b : Z
    //   3: ifne -> 7
    //   6: return
    //   7: getstatic e.a : [Ljavax/microedition/media/Player;
    //   10: iload_0
    //   11: aaload
    //   12: ifnull -> 54
    //   15: getstatic e.a : [Ljavax/microedition/media/Player;
    //   18: iload_0
    //   19: aaload
    //   20: invokeinterface stop : ()V
    //   25: getstatic e.a : [Ljavax/microedition/media/Player;
    //   28: iload_0
    //   29: aaload
    //   30: invokeinterface deallocate : ()V
    //   35: getstatic e.a : [Ljavax/microedition/media/Player;
    //   38: iload_0
    //   39: aaload
    //   40: invokeinterface close : ()V
    //   45: getstatic e.a : [Ljavax/microedition/media/Player;
    //   48: iload_0
    //   49: aconst_null
    //   50: aastore
    //   51: invokestatic g : ()V
    //   54: getstatic e.d : [I
    //   57: iload_0
    //   58: iconst_0
    //   59: iastore
    //   60: getstatic e.b : [I
    //   63: iload_0
    //   64: iconst_m1
    //   65: iastore
    //   66: return
  }
  
  static int b(int paramInt) {
    return (b == null) ? -1 : ((b != null) ? b[paramInt] : -1);
  }
  
  static void c() {
    try {
      for (byte b = 0; b < k; b++) {
        byte b1;
        c(b1 = b, 4);
      } 
      if (f.a == true)
        e(); 
      if (f.a == true)
        e(); 
      return;
    } catch (Exception exception) {
      return;
    } 
  }
  
  static void a(int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    k = new int[8];
    a = (d[])new int[n][16];
    a = (d[])new Image[n][1];
    a = (d[])new Graphics[n][1];
    a = (d[])new byte[n][2][];
    a = new d[n];
    paramInt3 = f.a(16);
    paramInt4 = f.a(16);
    k[3] = paramInt3;
    k[2] = 1 << paramInt3;
    k[4] = k[2] - 1;
    k[6] = paramInt4;
    k[5] = 1 << paramInt4;
    k[7] = k[5] - 1;
    a = (d[])new int[n][r][4];
    k[0] = paramInt1;
    k[1] = paramInt2;
    e = true;
  }
  
  private static final boolean a(int paramInt1, int paramInt2) {
    // Byte code:
    //   0: getstatic e.a : [[I
    //   3: iload_0
    //   4: aaload
    //   5: bipush #15
    //   7: iaload
    //   8: iload_1
    //   9: iand
    //   10: ifeq -> 15
    //   13: iconst_1
    //   14: ireturn
    //   15: iconst_0
    //   16: ireturn
  }
  
  private static final void a(int paramInt1, int paramInt2, boolean paramBoolean) {
    // Byte code:
    //   0: iload_2
    //   1: ifeq -> 17
    //   4: getstatic e.a : [[I
    //   7: iload_0
    //   8: aaload
    //   9: bipush #15
    //   11: dup2
    //   12: iaload
    //   13: iload_1
    //   14: ior
    //   15: iastore
    //   16: return
    //   17: getstatic e.a : [[I
    //   20: iload_0
    //   21: aaload
    //   22: bipush #15
    //   24: dup2
    //   25: iaload
    //   26: iload_1
    //   27: iconst_m1
    //   28: ixor
    //   29: iand
    //   30: iastore
    //   31: return
  }
  
  static void a(int paramInt1, byte[] paramArrayOfbyte1, byte[] paramArrayOfbyte2, byte[] paramArrayOfbyte3, d paramd, boolean paramBoolean, int paramInt2, int paramInt3, int paramInt4) {
    // Byte code:
    //   0: iload_0
    //   1: aload_1
    //   2: aload_2
    //   3: aconst_null
    //   4: aload #4
    //   6: iload_0
    //   7: bipush #16
    //   9: iload #7
    //   11: iload #8
    //   13: iconst_0
    //   14: istore_0
    //   15: istore #8
    //   17: istore #7
    //   19: istore #6
    //   21: istore #5
    //   23: astore #4
    //   25: astore_3
    //   26: astore_2
    //   27: astore_1
    //   28: istore_0
    //   29: getstatic e.e : Z
    //   32: ifeq -> 589
    //   35: iload_0
    //   36: iconst_0
    //   37: invokestatic a : (IZ)V
    //   40: getstatic e.a : [[[B
    //   43: iload_0
    //   44: aaload
    //   45: iconst_0
    //   46: aload_2
    //   47: aastore
    //   48: getstatic e.a : [[[B
    //   51: iload_0
    //   52: aaload
    //   53: iconst_1
    //   54: aload_3
    //   55: aastore
    //   56: getstatic e.a : [[I
    //   59: iload_0
    //   60: aaload
    //   61: iconst_2
    //   62: aload_1
    //   63: iconst_0
    //   64: invokestatic a : ([BI)S
    //   67: iastore
    //   68: getstatic e.a : [[I
    //   71: iload_0
    //   72: aaload
    //   73: iconst_3
    //   74: aload_1
    //   75: iconst_2
    //   76: invokestatic a : ([BI)S
    //   79: iastore
    //   80: getstatic e.a : [[I
    //   83: iload_0
    //   84: aaload
    //   85: iconst_5
    //   86: getstatic e.a : [[I
    //   89: iload_0
    //   90: aaload
    //   91: iconst_2
    //   92: iaload
    //   93: getstatic e.k : [I
    //   96: iconst_2
    //   97: iaload
    //   98: imul
    //   99: iastore
    //   100: getstatic e.a : [[I
    //   103: iload_0
    //   104: aaload
    //   105: bipush #6
    //   107: getstatic e.a : [[I
    //   110: iload_0
    //   111: aaload
    //   112: iconst_3
    //   113: iaload
    //   114: getstatic e.k : [I
    //   117: iconst_5
    //   118: iaload
    //   119: imul
    //   120: iastore
    //   121: getstatic e.a : [Ld;
    //   124: iload_0
    //   125: aload #4
    //   127: aastore
    //   128: iload #5
    //   130: iconst_m1
    //   131: if_icmple -> 437
    //   134: getstatic e.a : [[I
    //   137: iload_0
    //   138: aaload
    //   139: bipush #7
    //   141: getstatic e.k : [I
    //   144: iconst_0
    //   145: iaload
    //   146: getstatic e.k : [I
    //   149: iconst_4
    //   150: iaload
    //   151: iconst_m1
    //   152: ixor
    //   153: iand
    //   154: iconst_1
    //   155: getstatic e.k : [I
    //   158: iconst_2
    //   159: iaload
    //   160: imul
    //   161: iadd
    //   162: iastore
    //   163: getstatic e.a : [[I
    //   166: iload_0
    //   167: aaload
    //   168: bipush #8
    //   170: getstatic e.k : [I
    //   173: iconst_1
    //   174: iaload
    //   175: getstatic e.k : [I
    //   178: bipush #7
    //   180: iaload
    //   181: iconst_m1
    //   182: ixor
    //   183: iand
    //   184: iconst_1
    //   185: getstatic e.k : [I
    //   188: iconst_5
    //   189: iaload
    //   190: imul
    //   191: iadd
    //   192: iastore
    //   193: getstatic e.a : [[I
    //   196: iload_0
    //   197: aaload
    //   198: bipush #7
    //   200: iaload
    //   201: getstatic e.k : [I
    //   204: iconst_0
    //   205: iaload
    //   206: isub
    //   207: getstatic e.k : [I
    //   210: iconst_2
    //   211: iaload
    //   212: if_icmpge -> 231
    //   215: getstatic e.a : [[I
    //   218: iload_0
    //   219: aaload
    //   220: bipush #7
    //   222: dup2
    //   223: iaload
    //   224: getstatic e.k : [I
    //   227: iconst_2
    //   228: iaload
    //   229: iadd
    //   230: iastore
    //   231: getstatic e.a : [[I
    //   234: iload_0
    //   235: aaload
    //   236: bipush #8
    //   238: iaload
    //   239: getstatic e.k : [I
    //   242: iconst_1
    //   243: iaload
    //   244: isub
    //   245: getstatic e.k : [I
    //   248: iconst_5
    //   249: iaload
    //   250: if_icmpge -> 269
    //   253: getstatic e.a : [[I
    //   256: iload_0
    //   257: aaload
    //   258: bipush #8
    //   260: dup2
    //   261: iaload
    //   262: getstatic e.k : [I
    //   265: iconst_5
    //   266: iaload
    //   267: iadd
    //   268: iastore
    //   269: iload #5
    //   271: iload_0
    //   272: if_icmpne -> 380
    //   275: getstatic e.a : [[Ljavax/microedition/lcdui/Image;
    //   278: iload_0
    //   279: aaload
    //   280: iconst_0
    //   281: aaload
    //   282: ifnull -> 327
    //   285: getstatic e.a : [[Ljavax/microedition/lcdui/Image;
    //   288: iload_0
    //   289: aaload
    //   290: iconst_0
    //   291: aaload
    //   292: invokevirtual getWidth : ()I
    //   295: getstatic e.a : [[I
    //   298: iload_0
    //   299: aaload
    //   300: bipush #7
    //   302: iaload
    //   303: if_icmpne -> 327
    //   306: getstatic e.a : [[Ljavax/microedition/lcdui/Image;
    //   309: iload_0
    //   310: aaload
    //   311: iconst_0
    //   312: aaload
    //   313: invokevirtual getHeight : ()I
    //   316: getstatic e.a : [[I
    //   319: iload_0
    //   320: aaload
    //   321: bipush #8
    //   323: iaload
    //   324: if_icmpeq -> 410
    //   327: getstatic e.a : [[Ljavax/microedition/lcdui/Image;
    //   330: iload_0
    //   331: aaload
    //   332: iconst_0
    //   333: getstatic e.a : [[I
    //   336: iload_0
    //   337: aaload
    //   338: bipush #7
    //   340: iaload
    //   341: getstatic e.a : [[I
    //   344: iload_0
    //   345: aaload
    //   346: bipush #8
    //   348: iaload
    //   349: invokestatic createImage : (II)Ljavax/microedition/lcdui/Image;
    //   352: aastore
    //   353: getstatic e.a : [[Ljavax/microedition/lcdui/Graphics;
    //   356: iload_0
    //   357: aaload
    //   358: iconst_0
    //   359: getstatic e.a : [[Ljavax/microedition/lcdui/Image;
    //   362: iload_0
    //   363: aaload
    //   364: iconst_0
    //   365: aaload
    //   366: invokevirtual getGraphics : ()Ljavax/microedition/lcdui/Graphics;
    //   369: aastore
    //   370: iload_0
    //   371: bipush #64
    //   373: iconst_1
    //   374: invokestatic a : (IIZ)V
    //   377: goto -> 410
    //   380: getstatic e.a : [[Ljavax/microedition/lcdui/Image;
    //   383: iload_0
    //   384: aaload
    //   385: iconst_0
    //   386: getstatic e.a : [[Ljavax/microedition/lcdui/Image;
    //   389: iload #5
    //   391: aaload
    //   392: iconst_0
    //   393: aaload
    //   394: aastore
    //   395: getstatic e.a : [[Ljavax/microedition/lcdui/Graphics;
    //   398: iload_0
    //   399: aaload
    //   400: iconst_0
    //   401: getstatic e.a : [[Ljavax/microedition/lcdui/Graphics;
    //   404: iload #5
    //   406: aaload
    //   407: iconst_0
    //   408: aaload
    //   409: aastore
    //   410: iload_0
    //   411: iconst_4
    //   412: iconst_1
    //   413: invokestatic a : (IIZ)V
    //   416: iload_0
    //   417: bipush #64
    //   419: invokestatic a : (II)Z
    //   422: ifeq -> 433
    //   425: iload_0
    //   426: sipush #128
    //   429: iconst_1
    //   430: invokestatic a : (IIZ)V
    //   433: goto -> 437
    //   436: pop
    //   437: getstatic e.a : [[I
    //   440: iload_0
    //   441: aaload
    //   442: bipush #9
    //   444: iconst_m1
    //   445: iastore
    //   446: getstatic e.a : [[I
    //   449: iload_0
    //   450: aaload
    //   451: bipush #10
    //   453: iconst_m1
    //   454: iastore
    //   455: getstatic e.a : [[I
    //   458: iload_0
    //   459: aaload
    //   460: bipush #11
    //   462: iconst_m1
    //   463: iastore
    //   464: getstatic e.a : [[I
    //   467: iload_0
    //   468: aaload
    //   469: bipush #12
    //   471: iconst_m1
    //   472: iastore
    //   473: getstatic e.a : [[I
    //   476: iload_0
    //   477: aaload
    //   478: iconst_0
    //   479: iconst_1
    //   480: iastore
    //   481: getstatic e.a : [[I
    //   484: iload_0
    //   485: aaload
    //   486: iconst_1
    //   487: iconst_1
    //   488: iastore
    //   489: getstatic e.a : [[I
    //   492: iload_0
    //   493: aaload
    //   494: bipush #13
    //   496: iconst_0
    //   497: iastore
    //   498: getstatic e.a : [[I
    //   501: iload_0
    //   502: aaload
    //   503: bipush #14
    //   505: iconst_0
    //   506: iastore
    //   507: iload_0
    //   508: iconst_1
    //   509: iload #7
    //   511: iconst_1
    //   512: if_icmpne -> 519
    //   515: iconst_1
    //   516: goto -> 520
    //   519: iconst_0
    //   520: invokestatic a : (IIZ)V
    //   523: iload_0
    //   524: bipush #16
    //   526: iload #7
    //   528: ifne -> 535
    //   531: iconst_1
    //   532: goto -> 536
    //   535: iconst_0
    //   536: invokestatic a : (IIZ)V
    //   539: iload_0
    //   540: iconst_2
    //   541: iload #8
    //   543: iconst_1
    //   544: if_icmpne -> 551
    //   547: iconst_1
    //   548: goto -> 552
    //   551: iconst_0
    //   552: invokestatic a : (IIZ)V
    //   555: iload_0
    //   556: bipush #32
    //   558: iload #8
    //   560: ifne -> 567
    //   563: iconst_1
    //   564: goto -> 568
    //   567: iconst_0
    //   568: invokestatic a : (IIZ)V
    //   571: iload_0
    //   572: bipush #8
    //   574: iload #6
    //   576: bipush #32
    //   578: if_icmpne -> 585
    //   581: iconst_1
    //   582: goto -> 586
    //   585: iconst_0
    //   586: invokestatic a : (IIZ)V
    //   589: return
    // Exception table:
    //   from	to	target	type
    //   134	433	436	java/lang/Exception
  }
  
  static void h(int paramInt) {
    a(paramInt, true);
  }
  
  private static void a(int paramInt, boolean paramBoolean) {
    if (!e)
      return; 
    a[paramInt] = (d)new int[16];
    if (paramBoolean) {
      a[paramInt] = (d)new Image[1];
      a[paramInt] = (d)new Graphics[1];
    } 
    a[paramInt] = (d)new byte[2][];
    a[paramInt] = null;
  }
  
  static void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3) {
    // Byte code:
    //   0: getstatic e.e : Z
    //   3: ifne -> 7
    //   6: return
    //   7: getstatic e.k : [I
    //   10: iconst_0
    //   11: iaload
    //   12: istore #4
    //   14: getstatic e.k : [I
    //   17: iconst_1
    //   18: iaload
    //   19: istore #5
    //   21: iload_3
    //   22: iconst_m1
    //   23: if_icmpne -> 52
    //   26: iconst_0
    //   27: istore #6
    //   29: iload #6
    //   31: getstatic e.n : I
    //   34: if_icmpge -> 51
    //   37: aload_0
    //   38: iload_1
    //   39: iload_2
    //   40: iload #6
    //   42: invokestatic a : (Ljavax/microedition/lcdui/Graphics;III)V
    //   45: iinc #6, 1
    //   48: goto -> 29
    //   51: return
    //   52: getstatic e.a : [[I
    //   55: iload_3
    //   56: aaload
    //   57: dup
    //   58: astore #6
    //   60: iconst_0
    //   61: iaload
    //   62: iconst_1
    //   63: if_icmpne -> 74
    //   66: aload #6
    //   68: iconst_1
    //   69: iaload
    //   70: iconst_1
    //   71: if_icmpeq -> 75
    //   74: return
    //   75: aload #6
    //   77: bipush #13
    //   79: iaload
    //   80: istore #7
    //   82: aload #6
    //   84: bipush #14
    //   86: iaload
    //   87: istore #8
    //   89: iload_3
    //   90: iconst_4
    //   91: invokestatic a : (II)Z
    //   94: ifeq -> 1206
    //   97: iconst_0
    //   98: istore #9
    //   100: iconst_0
    //   101: istore #10
    //   103: iconst_0
    //   104: istore #11
    //   106: iconst_0
    //   107: istore #12
    //   109: aload_0
    //   110: invokestatic a : (Ljavax/microedition/lcdui/Graphics;)Z
    //   113: ifeq -> 140
    //   116: aload_0
    //   117: invokestatic a : (Ljavax/microedition/lcdui/Graphics;)I
    //   120: istore #9
    //   122: aload_0
    //   123: invokestatic b : (Ljavax/microedition/lcdui/Graphics;)I
    //   126: istore #10
    //   128: aload_0
    //   129: invokestatic c : (Ljavax/microedition/lcdui/Graphics;)I
    //   132: istore #11
    //   134: aload_0
    //   135: invokestatic d : (Ljavax/microedition/lcdui/Graphics;)I
    //   138: istore #12
    //   140: iload_3
    //   141: sipush #128
    //   144: invokestatic a : (II)Z
    //   147: ifeq -> 154
    //   150: iconst_0
    //   151: putstatic e.s : I
    //   154: iload #7
    //   156: getstatic e.k : [I
    //   159: iconst_3
    //   160: iaload
    //   161: ishr
    //   162: istore #13
    //   164: iload #8
    //   166: getstatic e.k : [I
    //   169: bipush #6
    //   171: iaload
    //   172: ishr
    //   173: istore #14
    //   175: iload #7
    //   177: getstatic e.k : [I
    //   180: iconst_0
    //   181: iaload
    //   182: iadd
    //   183: getstatic e.k : [I
    //   186: iconst_3
    //   187: iaload
    //   188: ishr
    //   189: istore #15
    //   191: iload #8
    //   193: getstatic e.k : [I
    //   196: iconst_1
    //   197: iaload
    //   198: iadd
    //   199: getstatic e.k : [I
    //   202: bipush #6
    //   204: iaload
    //   205: ishr
    //   206: istore #16
    //   208: iconst_0
    //   209: istore #17
    //   211: iconst_0
    //   212: istore #18
    //   214: iconst_0
    //   215: istore #19
    //   217: iconst_0
    //   218: istore #20
    //   220: aload #6
    //   222: bipush #10
    //   224: iaload
    //   225: iload #14
    //   227: if_icmpne -> 240
    //   230: aload #6
    //   232: bipush #12
    //   234: iaload
    //   235: iload #16
    //   237: if_icmpeq -> 331
    //   240: aload #6
    //   242: bipush #10
    //   244: iaload
    //   245: iload #14
    //   247: if_icmplt -> 260
    //   250: aload #6
    //   252: bipush #12
    //   254: iaload
    //   255: iload #16
    //   257: if_icmpge -> 297
    //   260: aload #6
    //   262: bipush #12
    //   264: iaload
    //   265: iload #14
    //   267: if_icmpge -> 281
    //   270: iload #14
    //   272: istore #19
    //   274: iload #16
    //   276: istore #20
    //   278: goto -> 331
    //   281: aload #6
    //   283: bipush #12
    //   285: iaload
    //   286: iconst_1
    //   287: iadd
    //   288: istore #19
    //   290: iload #16
    //   292: istore #20
    //   294: goto -> 331
    //   297: aload #6
    //   299: bipush #10
    //   301: iaload
    //   302: iload #16
    //   304: if_icmple -> 318
    //   307: iload #14
    //   309: istore #19
    //   311: iload #16
    //   313: istore #20
    //   315: goto -> 331
    //   318: iload #14
    //   320: istore #19
    //   322: aload #6
    //   324: bipush #10
    //   326: iaload
    //   327: iconst_1
    //   328: isub
    //   329: istore #20
    //   331: aload #6
    //   333: bipush #9
    //   335: iaload
    //   336: iload #13
    //   338: if_icmpne -> 351
    //   341: aload #6
    //   343: bipush #11
    //   345: iaload
    //   346: iload #15
    //   348: if_icmpeq -> 575
    //   351: aload #6
    //   353: bipush #9
    //   355: iaload
    //   356: iload #13
    //   358: if_icmplt -> 371
    //   361: aload #6
    //   363: bipush #11
    //   365: iaload
    //   366: iload #15
    //   368: if_icmpge -> 408
    //   371: aload #6
    //   373: bipush #11
    //   375: iaload
    //   376: iload #13
    //   378: if_icmpge -> 392
    //   381: iload #13
    //   383: istore #17
    //   385: iload #15
    //   387: istore #18
    //   389: goto -> 442
    //   392: aload #6
    //   394: bipush #11
    //   396: iaload
    //   397: iconst_1
    //   398: iadd
    //   399: istore #17
    //   401: iload #15
    //   403: istore #18
    //   405: goto -> 442
    //   408: aload #6
    //   410: bipush #9
    //   412: iaload
    //   413: iload #15
    //   415: if_icmple -> 429
    //   418: iload #13
    //   420: istore #17
    //   422: iload #15
    //   424: istore #18
    //   426: goto -> 442
    //   429: iload #13
    //   431: istore #17
    //   433: aload #6
    //   435: bipush #9
    //   437: iaload
    //   438: iconst_1
    //   439: isub
    //   440: istore #18
    //   442: iload #16
    //   444: iload #14
    //   446: isub
    //   447: istore #21
    //   449: iload #14
    //   451: istore #22
    //   453: aload #6
    //   455: bipush #10
    //   457: iaload
    //   458: iload #14
    //   460: if_icmpne -> 473
    //   463: aload #6
    //   465: bipush #12
    //   467: iaload
    //   468: iload #16
    //   470: if_icmpeq -> 532
    //   473: aload #6
    //   475: bipush #10
    //   477: iaload
    //   478: iload #14
    //   480: if_icmplt -> 493
    //   483: aload #6
    //   485: bipush #12
    //   487: iaload
    //   488: iload #16
    //   490: if_icmpge -> 508
    //   493: iload #21
    //   495: iload #20
    //   497: iload #19
    //   499: isub
    //   500: iconst_1
    //   501: iadd
    //   502: isub
    //   503: istore #21
    //   505: goto -> 532
    //   508: iload #21
    //   510: iload #20
    //   512: iload #19
    //   514: isub
    //   515: iconst_1
    //   516: iadd
    //   517: isub
    //   518: istore #21
    //   520: iload #22
    //   522: iload #20
    //   524: iload #19
    //   526: isub
    //   527: iconst_1
    //   528: iadd
    //   529: iadd
    //   530: istore #22
    //   532: iload #21
    //   534: iflt -> 561
    //   537: getstatic e.a : [[Ljavax/microedition/lcdui/Graphics;
    //   540: iload_3
    //   541: aaload
    //   542: iconst_0
    //   543: aaload
    //   544: iload_3
    //   545: iload #17
    //   547: iload #22
    //   549: iload #18
    //   551: iload #17
    //   553: isub
    //   554: iload #21
    //   556: iconst_0
    //   557: iconst_0
    //   558: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIII)V
    //   561: aload #6
    //   563: bipush #9
    //   565: iload #13
    //   567: iastore
    //   568: aload #6
    //   570: bipush #11
    //   572: iload #15
    //   574: iastore
    //   575: aload #6
    //   577: bipush #10
    //   579: iaload
    //   580: iload #14
    //   582: if_icmpne -> 595
    //   585: aload #6
    //   587: bipush #12
    //   589: iaload
    //   590: iload #16
    //   592: if_icmpeq -> 636
    //   595: getstatic e.a : [[Ljavax/microedition/lcdui/Graphics;
    //   598: iload_3
    //   599: aaload
    //   600: iconst_0
    //   601: aaload
    //   602: iload_3
    //   603: iload #13
    //   605: iload #19
    //   607: iload #15
    //   609: iload #13
    //   611: isub
    //   612: iload #20
    //   614: iload #19
    //   616: isub
    //   617: iconst_0
    //   618: iconst_0
    //   619: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIII)V
    //   622: aload #6
    //   624: bipush #10
    //   626: iload #14
    //   628: iastore
    //   629: aload #6
    //   631: bipush #12
    //   633: iload #16
    //   635: iastore
    //   636: aload_0
    //   637: ifnull -> 1331
    //   640: iconst_0
    //   641: istore #13
    //   643: iload_3
    //   644: sipush #273
    //   647: invokestatic a : (II)Z
    //   650: ifne -> 712
    //   653: iload #7
    //   655: ifge -> 672
    //   658: iload_1
    //   659: iload #7
    //   661: isub
    //   662: istore_1
    //   663: iconst_0
    //   664: istore #7
    //   666: iconst_1
    //   667: istore #13
    //   669: goto -> 730
    //   672: iload #7
    //   674: aload #6
    //   676: iconst_5
    //   677: iaload
    //   678: iload #4
    //   680: isub
    //   681: if_icmple -> 730
    //   684: iload_1
    //   685: iload #7
    //   687: aload #6
    //   689: iconst_5
    //   690: iaload
    //   691: iload #4
    //   693: isub
    //   694: isub
    //   695: isub
    //   696: istore_1
    //   697: aload #6
    //   699: iconst_5
    //   700: iaload
    //   701: iload #4
    //   703: isub
    //   704: istore #7
    //   706: iconst_1
    //   707: istore #13
    //   709: goto -> 730
    //   712: iload #7
    //   714: ifge -> 730
    //   717: iload #7
    //   719: aload #6
    //   721: bipush #7
    //   723: iaload
    //   724: iadd
    //   725: istore #7
    //   727: goto -> 712
    //   730: iload_3
    //   731: sipush #290
    //   734: invokestatic a : (II)Z
    //   737: ifne -> 802
    //   740: iload #8
    //   742: ifge -> 759
    //   745: iload_2
    //   746: iload #8
    //   748: isub
    //   749: istore_2
    //   750: iconst_0
    //   751: istore #8
    //   753: iconst_1
    //   754: istore #13
    //   756: goto -> 820
    //   759: iload #8
    //   761: aload #6
    //   763: bipush #6
    //   765: iaload
    //   766: iload #5
    //   768: isub
    //   769: if_icmple -> 820
    //   772: iload_2
    //   773: iload #8
    //   775: aload #6
    //   777: bipush #6
    //   779: iaload
    //   780: iload #5
    //   782: isub
    //   783: isub
    //   784: isub
    //   785: istore_2
    //   786: aload #6
    //   788: bipush #6
    //   790: iaload
    //   791: iload #5
    //   793: isub
    //   794: istore #8
    //   796: iconst_1
    //   797: istore #13
    //   799: goto -> 820
    //   802: iload #8
    //   804: ifge -> 820
    //   807: iload #8
    //   809: aload #6
    //   811: bipush #8
    //   813: iaload
    //   814: iadd
    //   815: istore #8
    //   817: goto -> 802
    //   820: iload #7
    //   822: aload #6
    //   824: bipush #7
    //   826: iaload
    //   827: irem
    //   828: istore #14
    //   830: iload #8
    //   832: aload #6
    //   834: bipush #8
    //   836: iaload
    //   837: irem
    //   838: istore #15
    //   840: iload #7
    //   842: iload #4
    //   844: iadd
    //   845: aload #6
    //   847: bipush #7
    //   849: iaload
    //   850: irem
    //   851: istore #16
    //   853: iload #8
    //   855: iload #5
    //   857: iadd
    //   858: aload #6
    //   860: bipush #8
    //   862: iaload
    //   863: irem
    //   864: istore #17
    //   866: aload_0
    //   867: iload #9
    //   869: iload #10
    //   871: iload #11
    //   873: iload #12
    //   875: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   878: iload #16
    //   880: iload #14
    //   882: if_icmple -> 979
    //   885: iload #17
    //   887: iload #15
    //   889: if_icmple -> 916
    //   892: aload_0
    //   893: iload_3
    //   894: iload #14
    //   896: iload #15
    //   898: iload #4
    //   900: iload #5
    //   902: iload_1
    //   903: iconst_0
    //   904: iadd
    //   905: iload_2
    //   906: iconst_0
    //   907: iadd
    //   908: iload #13
    //   910: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIIIZ)V
    //   913: goto -> 1193
    //   916: aload_0
    //   917: iload_3
    //   918: iload #14
    //   920: iload #15
    //   922: iload #4
    //   924: iload #5
    //   926: iload #17
    //   928: isub
    //   929: iload_1
    //   930: iconst_0
    //   931: iadd
    //   932: iload_2
    //   933: iconst_0
    //   934: iadd
    //   935: iload #13
    //   937: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIIIZ)V
    //   940: aload_0
    //   941: iload #9
    //   943: iload #10
    //   945: iload #11
    //   947: iload #12
    //   949: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   952: aload_0
    //   953: iload_3
    //   954: iload #14
    //   956: iconst_0
    //   957: iload #4
    //   959: iload #17
    //   961: iload_1
    //   962: iconst_0
    //   963: iadd
    //   964: iload #5
    //   966: iload #17
    //   968: isub
    //   969: iload_2
    //   970: iadd
    //   971: iload #13
    //   973: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIIIZ)V
    //   976: goto -> 1193
    //   979: iload #17
    //   981: iload #15
    //   983: if_icmple -> 1049
    //   986: aload_0
    //   987: iload_3
    //   988: iload #14
    //   990: iload #15
    //   992: iload #4
    //   994: iload #16
    //   996: isub
    //   997: iload #5
    //   999: iload_1
    //   1000: iconst_0
    //   1001: iadd
    //   1002: iload_2
    //   1003: iconst_0
    //   1004: iadd
    //   1005: iload #13
    //   1007: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIIIZ)V
    //   1010: aload_0
    //   1011: iload #9
    //   1013: iload #10
    //   1015: iload #11
    //   1017: iload #12
    //   1019: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   1022: aload_0
    //   1023: iload_3
    //   1024: iconst_0
    //   1025: iload #15
    //   1027: iload #16
    //   1029: iload #5
    //   1031: iload #4
    //   1033: iload #16
    //   1035: isub
    //   1036: iload_1
    //   1037: iadd
    //   1038: iload_2
    //   1039: iconst_0
    //   1040: iadd
    //   1041: iload #13
    //   1043: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIIIZ)V
    //   1046: goto -> 1193
    //   1049: aload_0
    //   1050: iload_3
    //   1051: iload #14
    //   1053: iload #15
    //   1055: iload #4
    //   1057: iload #16
    //   1059: isub
    //   1060: iload #5
    //   1062: iload #17
    //   1064: isub
    //   1065: iload_1
    //   1066: iconst_0
    //   1067: iadd
    //   1068: iload_2
    //   1069: iconst_0
    //   1070: iadd
    //   1071: iload #13
    //   1073: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIIIZ)V
    //   1076: aload_0
    //   1077: iload #9
    //   1079: iload #10
    //   1081: iload #11
    //   1083: iload #12
    //   1085: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   1088: aload_0
    //   1089: iload_3
    //   1090: iload #14
    //   1092: iconst_0
    //   1093: iload #4
    //   1095: iload #16
    //   1097: isub
    //   1098: iload #17
    //   1100: iload_1
    //   1101: iconst_0
    //   1102: iadd
    //   1103: iload #5
    //   1105: iload #17
    //   1107: isub
    //   1108: iload_2
    //   1109: iadd
    //   1110: iload #13
    //   1112: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIIIZ)V
    //   1115: aload_0
    //   1116: iload #9
    //   1118: iload #10
    //   1120: iload #11
    //   1122: iload #12
    //   1124: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   1127: aload_0
    //   1128: iload_3
    //   1129: iconst_0
    //   1130: iload #15
    //   1132: iload #16
    //   1134: iload #5
    //   1136: iload #17
    //   1138: isub
    //   1139: iload #4
    //   1141: iload #16
    //   1143: isub
    //   1144: iload_1
    //   1145: iadd
    //   1146: iload_2
    //   1147: iconst_0
    //   1148: iadd
    //   1149: iload #13
    //   1151: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIIIZ)V
    //   1154: aload_0
    //   1155: iload #9
    //   1157: iload #10
    //   1159: iload #11
    //   1161: iload #12
    //   1163: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   1166: aload_0
    //   1167: iload_3
    //   1168: iconst_0
    //   1169: iconst_0
    //   1170: iload #16
    //   1172: iload #17
    //   1174: iload #4
    //   1176: iload #16
    //   1178: isub
    //   1179: iload_1
    //   1180: iadd
    //   1181: iload #5
    //   1183: iload #17
    //   1185: isub
    //   1186: iload_2
    //   1187: iadd
    //   1188: iload #13
    //   1190: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIIIZ)V
    //   1193: aload_0
    //   1194: iload #9
    //   1196: iload #10
    //   1198: iload #11
    //   1200: iload #12
    //   1202: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   1205: return
    //   1206: aload_0
    //   1207: ifnull -> 1331
    //   1210: iload #7
    //   1212: getstatic e.k : [I
    //   1215: iconst_3
    //   1216: iaload
    //   1217: ishr
    //   1218: istore #9
    //   1220: iload #8
    //   1222: getstatic e.k : [I
    //   1225: bipush #6
    //   1227: iaload
    //   1228: ishr
    //   1229: istore #10
    //   1231: iload #4
    //   1233: getstatic e.k : [I
    //   1236: iconst_3
    //   1237: iaload
    //   1238: ishr
    //   1239: dup
    //   1240: istore #11
    //   1242: getstatic e.k : [I
    //   1245: iconst_3
    //   1246: iaload
    //   1247: ishl
    //   1248: iload #4
    //   1250: if_icmpge -> 1256
    //   1253: iinc #11, 1
    //   1256: iload #5
    //   1258: getstatic e.k : [I
    //   1261: bipush #6
    //   1263: iaload
    //   1264: ishr
    //   1265: dup
    //   1266: istore #12
    //   1268: getstatic e.k : [I
    //   1271: bipush #6
    //   1273: iaload
    //   1274: ishl
    //   1275: iload #5
    //   1277: if_icmpge -> 1283
    //   1280: iinc #12, 1
    //   1283: iload #9
    //   1285: getstatic e.k : [I
    //   1288: iconst_3
    //   1289: iaload
    //   1290: ishl
    //   1291: iload #7
    //   1293: isub
    //   1294: istore #13
    //   1296: iload #10
    //   1298: getstatic e.k : [I
    //   1301: bipush #6
    //   1303: iaload
    //   1304: ishl
    //   1305: iload #8
    //   1307: isub
    //   1308: istore #14
    //   1310: aload_0
    //   1311: iload_3
    //   1312: iload #9
    //   1314: iload #10
    //   1316: iload #11
    //   1318: iload #12
    //   1320: iload #13
    //   1322: iload_1
    //   1323: iadd
    //   1324: iload #14
    //   1326: iload_2
    //   1327: iadd
    //   1328: invokestatic a : (Ljavax/microedition/lcdui/Graphics;IIIIIII)V
    //   1331: return
  }
  
  private static void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6, int paramInt7, boolean paramBoolean) {
    int i = f.a();
    int j = f.b();
    if (paramBoolean) {
      if (paramInt6 > i || paramInt7 > j || paramInt6 + paramInt4 < 0 || paramInt7 + paramInt5 < 0)
        return; 
      f.a(paramGraphics, paramInt6, paramInt7, paramInt4, paramInt5);
      f.a(paramGraphics, 0, 0, f.a(), f.b());
      f.a(paramGraphics, (Image)a[paramInt1][0], paramInt6 - paramInt2, paramInt7 - paramInt3, 20);
      return;
    } 
    f.a(paramGraphics, paramInt6, paramInt7, paramInt4, paramInt5);
    f.a(paramGraphics, (Image)a[paramInt1][0], paramInt6 - paramInt2, paramInt7 - paramInt3, 20);
  }
  
  static final void i(int paramInt) {
    a((Graphics)null, 0, 0, 0);
  }
  
  private static void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6, int paramInt7) {
    boolean bool1 = a(paramInt1, 4);
    boolean bool2 = a(paramInt1, 1);
    boolean bool3 = a(paramInt1, 2);
    d d1 = a[paramInt1][2];
    d d2 = a[paramInt1][3];
    int i = k[2];
    int j = k[5];
    if (bool1) {
      paramInt6 = (paramInt2 << k[3]) % a[paramInt1][7] + paramInt6;
      paramInt7 = (paramInt3 << k[6]) % a[paramInt1][8] + paramInt7;
      if (paramInt6 < 0)
        paramInt6 += a[paramInt1][7]; 
      if (paramInt7 < 0)
        paramInt7 += a[paramInt1][8]; 
    } else {
      paramInt6 = paramInt6;
      paramInt7 = paramInt7;
    } 
    if (bool2) {
      while (paramInt2 < 0)
        paramInt2 += d1; 
      while (paramInt2 >= d1)
        paramInt2 -= d1; 
    } else if (!a(paramInt1, 16)) {
      if (paramInt2 < 0) {
        paramInt6 -= paramInt2 * i;
        paramInt4 += paramInt2;
        paramInt2 = 0;
        if (bool1 && paramInt6 >= a[paramInt1][7])
          paramInt6 = 0; 
      } 
      if (paramInt2 + paramInt4 >= d1)
        paramInt4 = d1 - paramInt2 - 1; 
      if (paramInt4 < 0)
        return; 
    } 
    if (bool3) {
      while (paramInt3 < 0)
        paramInt3 += d2; 
      while (paramInt3 >= d2)
        paramInt3 -= d2; 
    } else if (!a(paramInt1, 32)) {
      if (paramInt3 < 0) {
        paramInt7 -= paramInt3 * j;
        paramInt5 += paramInt3;
        paramInt3 = 0;
        if (bool1 && paramInt7 >= a[paramInt1][8])
          paramInt7 = 0; 
      } 
      if (paramInt3 + paramInt5 >= d2)
        paramInt5 = d2 - paramInt3 - 1; 
      if (paramInt5 < 0)
        return; 
    } 
    int k = paramInt6;
    int m = paramInt7;
    while (paramInt5-- >= 0) {
      k = paramInt6;
      int n = paramInt4;
      int i1 = paramInt2;
      while (n-- >= 0) {
        int i2 = i1 + paramInt3 * d1;
        int i3 = d1 * d2;
        if (i2 < i3) {
          int i4;
          if (!(i4 = ((i3 = a(paramInt1, 0, i2, true)) == 65535) ? 1 : 0)) {
            int i5 = i2;
            i4 = 1;
            i4 = paramInt1;
            d d3 = a[i4][2];
            i4 = i5 / d3;
            i4 = i5 % d3;
            i5 = 1;
            i4 = i4;
            if (a[i4][i5] == null) {
              i2 = 0;
            } else {
              i5 = i2;
              i4 = 1;
              i2 = a(i4 = paramInt1, 1, i5, false);
            } 
            if (a[paramInt1].c() == 0) {
              a[paramInt1].b(paramGraphics, i3, k, m, i2);
            } else {
              i4 = k;
              i5 = m;
              if ((i2 & 0x1) != 0)
                i4 += i; 
              if ((i2 & 0x2) != 0)
                i5 += j; 
              a[paramInt1].a(paramGraphics, i3, i4, i5, i2);
            } 
          } 
        } 
        k += i;
        if (++i1 >= d1)
          if (bool2) {
            i1 = 0;
          } else {
            break;
          }  
        if (bool1 && k >= a[paramInt1][7])
          k = 0; 
      } 
      m += j;
      if (++paramInt3 >= d2)
        if (bool3) {
          paramInt3 = 0;
        } else {
          break;
        }  
      if (bool1 && m >= a[paramInt1][8])
        m = 0; 
    } 
    if (a(paramInt1, 128)) {
      int n;
      d d3;
      int i1;
      d d4;
      if (k > paramInt6) {
        int i2 = k;
        i1 = 0;
      } else {
        d3 = a[paramInt1][7];
        i1 = k;
      } 
      if (m > paramInt7) {
        int i2 = m;
        n = 0;
      } else {
        d4 = a[paramInt1][8];
        n = m;
      } 
      for (paramInt2 = 0; paramInt2 < 4; paramInt2++) {
        if (((paramInt2 != 1 && paramInt2 != 3) || i1 != 0) && ((paramInt2 != 2 && paramInt2 != 3) || n != 0)) {
          paramInt3 = (paramInt2 == 0 || paramInt2 == 2) ? paramInt6 : 0;
          paramInt4 = (paramInt2 == 0 || paramInt2 == 1) ? paramInt7 : 0;
          paramInt5 = (paramInt2 == 0 || paramInt2 == 2) ? (d3 - paramInt6) : i1;
          int i2 = (paramInt2 == 0 || paramInt2 == 1) ? (d4 - paramInt7) : n;
          b(paramInt1, paramInt3, paramInt4, paramInt5, i2);
        } 
      } 
    } 
  }
  
  private static final void b(int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5) {
    // Byte code:
    //   0: getstatic e.a : [[[I
    //   3: iload_0
    //   4: aaload
    //   5: getstatic e.s : I
    //   8: aaload
    //   9: dup
    //   10: astore_0
    //   11: iconst_0
    //   12: iload_1
    //   13: iastore
    //   14: aload_0
    //   15: iconst_1
    //   16: iload_2
    //   17: iastore
    //   18: aload_0
    //   19: iconst_2
    //   20: iload_3
    //   21: iastore
    //   22: aload_0
    //   23: iconst_3
    //   24: iload #4
    //   26: iastore
    //   27: getstatic e.s : I
    //   30: iconst_1
    //   31: iadd
    //   32: putstatic e.s : I
    //   35: return
  }
  
  private static final int b(int paramInt1, int paramInt2) {
    return a(paramInt1, 8) ? (a[paramInt1][6] - k[1] - paramInt2) : paramInt2;
  }
  
  static final void a(int paramInt1, int paramInt2, int paramInt3) {
    // Byte code:
    //   0: getstatic e.a : [[I
    //   3: iconst_0
    //   4: aaload
    //   5: bipush #13
    //   7: iload_1
    //   8: iastore
    //   9: getstatic e.a : [[I
    //   12: iconst_0
    //   13: aaload
    //   14: bipush #14
    //   16: iconst_0
    //   17: iload_2
    //   18: invokestatic b : (II)I
    //   21: iastore
    //   22: iconst_0
    //   23: bipush #16
    //   25: invokestatic a : (II)Z
    //   28: ifeq -> 101
    //   31: getstatic e.a : [[I
    //   34: iconst_0
    //   35: aaload
    //   36: bipush #13
    //   38: iaload
    //   39: ifge -> 54
    //   42: getstatic e.a : [[I
    //   45: iconst_0
    //   46: aaload
    //   47: bipush #13
    //   49: iconst_0
    //   50: iastore
    //   51: goto -> 101
    //   54: getstatic e.a : [[I
    //   57: iconst_0
    //   58: aaload
    //   59: bipush #13
    //   61: iaload
    //   62: getstatic e.k : [I
    //   65: iconst_0
    //   66: iaload
    //   67: iadd
    //   68: getstatic e.a : [[I
    //   71: iconst_0
    //   72: aaload
    //   73: iconst_5
    //   74: iaload
    //   75: if_icmplt -> 101
    //   78: getstatic e.a : [[I
    //   81: iconst_0
    //   82: aaload
    //   83: bipush #13
    //   85: getstatic e.a : [[I
    //   88: iconst_0
    //   89: aaload
    //   90: iconst_5
    //   91: iaload
    //   92: getstatic e.k : [I
    //   95: iconst_0
    //   96: iaload
    //   97: isub
    //   98: iconst_1
    //   99: isub
    //   100: iastore
    //   101: iconst_0
    //   102: bipush #32
    //   104: invokestatic a : (II)Z
    //   107: ifeq -> 180
    //   110: getstatic e.a : [[I
    //   113: iconst_0
    //   114: aaload
    //   115: bipush #14
    //   117: iaload
    //   118: ifge -> 131
    //   121: getstatic e.a : [[I
    //   124: iconst_0
    //   125: aaload
    //   126: bipush #14
    //   128: iconst_0
    //   129: iastore
    //   130: return
    //   131: getstatic e.a : [[I
    //   134: iconst_0
    //   135: aaload
    //   136: bipush #14
    //   138: iaload
    //   139: getstatic e.k : [I
    //   142: iconst_1
    //   143: iaload
    //   144: iadd
    //   145: getstatic e.a : [[I
    //   148: iconst_0
    //   149: aaload
    //   150: bipush #6
    //   152: iaload
    //   153: if_icmplt -> 180
    //   156: getstatic e.a : [[I
    //   159: iconst_0
    //   160: aaload
    //   161: bipush #14
    //   163: getstatic e.a : [[I
    //   166: iconst_0
    //   167: aaload
    //   168: bipush #6
    //   170: iaload
    //   171: getstatic e.k : [I
    //   174: iconst_1
    //   175: iaload
    //   176: isub
    //   177: iconst_1
    //   178: isub
    //   179: iastore
    //   180: return
  }
  
  static final int c(int paramInt) {
    return a[0][13];
  }
  
  static final int d(int paramInt) {
    return a(0, 8) ? (a[0][6] - k[1] - a[0][14]) : a[0][14];
  }
  
  static final int e(int paramInt) {
    return a[0][5];
  }
  
  static final int f(int paramInt) {
    return a[0][6];
  }
  
  static final int g(int paramInt) {
    return a[paramInt][2];
  }
  
  static final int h(int paramInt) {
    return a[paramInt][3];
  }
  
  static final int a(int paramInt1, int paramInt2, int paramInt3) {
    paramInt3 = b(paramInt1, paramInt3);
    return paramInt1 = a(paramInt1, 0, paramInt2, paramInt3, true);
  }
  
  private static int a(int paramInt1, int paramInt2, int paramInt3, boolean paramBoolean) {
    // Byte code:
    //   0: iload_3
    //   1: ifeq -> 21
    //   4: getstatic e.a : [[[B
    //   7: iload_0
    //   8: aaload
    //   9: iload_1
    //   10: aaload
    //   11: iload_2
    //   12: iconst_1
    //   13: ishl
    //   14: invokestatic a : ([BI)S
    //   17: ldc 65535
    //   19: iand
    //   20: ireturn
    //   21: getstatic e.a : [[[B
    //   24: iload_0
    //   25: aaload
    //   26: iload_1
    //   27: aaload
    //   28: iload_2
    //   29: baload
    //   30: sipush #255
    //   33: iand
    //   34: ireturn
  }
  
  private static int a(int paramInt1, int paramInt2, int paramInt3, int paramInt4, boolean paramBoolean) {
    d d1 = a[paramInt1][2];
    return a(paramInt1, paramInt2, paramInt4 * d1 + paramInt3, paramBoolean);
  }
}


/* Location:              /home/takurukagami/Downloads/ZombieInfection2_LG_GT500_EN_IGP_ATT_MRC_TS_128_GT505.jar!/e.class
 * Java compiler version: 1 (45.3)
 * JD-Core Version:       1.1.3
 */