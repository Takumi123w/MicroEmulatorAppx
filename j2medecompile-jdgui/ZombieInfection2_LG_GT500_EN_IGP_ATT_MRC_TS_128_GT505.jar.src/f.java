import java.io.ByteArrayInputStream;
import java.io.InputStream;
import java.util.Hashtable;
import java.util.Random;
import javax.microedition.lcdui.Canvas;
import javax.microedition.lcdui.Display;
import javax.microedition.lcdui.Displayable;
import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.Image;
import javax.microedition.midlet.MIDlet;
import javax.microedition.rms.RecordStore;
import javax.microedition.rms.RecordStoreException;

public abstract class f extends Canvas implements Runnable {
  public static Graphics a = null;
  
  private static Graphics b = null;
  
  private static Graphics c = null;
  
  static boolean a;
  
  private static int e;
  
  private static long a;
  
  private static int f = true;
  
  private static int g = true;
  
  private static Display a;
  
  private static boolean c;
  
  static MIDlet a;
  
  private static int h = 66;
  
  private long b;
  
  private static int i = -1;
  
  private static Image a = null;
  
  private static Graphics d = null;
  
  private static boolean d = true;
  
  static int a;
  
  private static long c;
  
  private static int j;
  
  static int b;
  
  static f a;
  
  private static byte[] a;
  
  private static byte[] b;
  
  private static int k = -9999;
  
  private static int l;
  
  private static Hashtable a;
  
  private static Hashtable b;
  
  private static int m = 24;
  
  private static int n = 256;
  
  private static Random a;
  
  private static int[] a;
  
  private static int[] b;
  
  private static int o = 256;
  
  private static int p = d(90);
  
  private static int q = d(180);
  
  private static int r = d(270);
  
  static final int c = d(360);
  
  private static int s = 804;
  
  private static String a;
  
  private static InputStream a;
  
  private static int t;
  
  private static byte[] c;
  
  private static int u;
  
  private static int v;
  
  private static short a;
  
  private static int[] c;
  
  private static short b;
  
  private static short[] a;
  
  private static int w;
  
  static int d;
  
  private static boolean e;
  
  private static byte[] d;
  
  private static byte[][] a;
  
  private static byte[] e;
  
  private static int x;
  
  private static long d;
  
  private static long e;
  
  private static byte[] f;
  
  private static int y;
  
  private static short[] b;
  
  private static int z = 0;
  
  private static String b = "UTF-8";
  
  private static int[] d;
  
  private static byte[][] b;
  
  private static int[] e;
  
  private static int[][] a;
  
  private static String[][] a;
  
  private static RecordStore a;
  
  private static int A;
  
  private static int[] f;
  
  private static Image b;
  
  private static boolean f = false;
  
  static final boolean b = false;
  
  private static boolean g = false;
  
  private static int B = 0;
  
  private static int[][] b = null;
  
  private static Image c = null;
  
  private static Graphics e = null;
  
  private static int C = 0;
  
  private static int D = 0;
  
  private static int E;
  
  private static int F;
  
  private static int G;
  
  private static int H;
  
  private static int I;
  
  abstract void a();
  
  public void b() {}
  
  public f(Object paramObject1, Object paramObject2) {
    a = (RecordStore)this;
    e = -1;
    c = true;
    a = (RecordStore)paramObject1;
    a = (RecordStore)paramObject2;
    j();
    b = (int[][])new Hashtable();
    (a = (RecordStore)new Hashtable()).put(new Integer(48), new Integer(6));
    a.put(new Integer(49), new Integer(7));
    a.put(new Integer(50), new Integer(1));
    a.put(new Integer(51), new Integer(9));
    a.put(new Integer(52), new Integer(3));
    a.put(new Integer(53), new Integer(5));
    a.put(new Integer(54), new Integer(4));
    a.put(new Integer(55), new Integer(13));
    a.put(new Integer(56), new Integer(2));
    a.put(new Integer(57), new Integer(15));
    a.put(new Integer(35), new Integer(17));
    a.put(new Integer(42), new Integer(16));
    a.put(new Integer(-6), new Integer(18));
    a.put(new Integer(-7), new Integer(19));
    b.put(new Integer(-5), new Integer(5));
    b.put(new Integer(-1), new Integer(1));
    b.put(new Integer(-2), new Integer(2));
    b.put(new Integer(-3), new Integer(3));
    b.put(new Integer(-4), new Integer(4));
    c = System.currentTimeMillis();
    this.b = (int[][])c;
  }
  
  protected final void c() {
    if (e >= null)
      return; 
    f = true;
    g = true;
    a = (RecordStore)new byte[m];
    b = (int[][])new byte[m];
    long l = System.currentTimeMillis();
    if (a == null) {
      a = (RecordStore)new Random(l);
    } else {
      a.setSeed(l);
    } 
    e = false;
    (new Thread(this)).start();
  }
  
  protected final void d() {
    if (a != null) {
      long l = System.currentTimeMillis();
      c = l;
      this.b = l;
      a = false;
      j();
      if (c == null)
        repaint(); 
      e();
    } 
  }
  
  public void hideNotify() {
    if (a == null) {
      a = true;
      e.c();
    } 
  }
  
  public void showNotify() {
    d();
  }
  
  public void sizeChanged(int paramInt1, int paramInt2) {
    f = paramInt1;
    g = paramInt2;
  }
  
  private void j() {
    setFullScreenMode(true);
    if (a != null && a.getCurrent() != this)
      a.setCurrent((Displayable)this); 
  }
  
  public void run() {
    try {
      j();
      c = false;
      while (e >= null) {
        if (a == null) {
          repaint();
          serviceRepaints();
          b();
          long l = System.currentTimeMillis();
          this.b = Math.min(this.b, l);
          while (l - this.b < h) {
            Thread.yield();
            l = System.currentTimeMillis();
            this.b = Math.min(this.b, l);
          } 
          this.b = System.currentTimeMillis();
          continue;
        } 
        this.b = Math.min(this.b, System.currentTimeMillis());
        Thread.yield();
      } 
    } catch (Exception exception) {
      e = -1;
    } 
    a = null;
    b = null;
    a = null;
    a.notifyDestroyed();
  }
  
  public void paint(Graphics paramGraphics) {
    paramGraphics = paramGraphics;
    this = this;
    c = (Image)paramGraphics;
    if (a != null || c != null)
      return; 
    c = true;
    for (byte b = 0; b < m; b++) {
      a[b] = (RecordStore)b[b];
      if (b[b] != null)
        if (b[b] < null) {
          b[b] = false;
        } else if (b[b] < 126) {
          b[b] = (byte)(b[b] + 1);
          if (b >= 18)
            b[b] = -b[b]; 
        }  
    } 
    if (l > 0) {
      if (l != Integer.MAX_VALUE)
        l -= a; 
      e();
    } 
    if ((a = (int)((a = System.currentTimeMillis()) - c)) < null)
      a = false; 
    if (a > 'Ϩ')
      a = 'Ϩ'; 
    c = (Image)a;
    j += a;
    b++;
    try {
      a = (RecordStore)(b = (int[][])paramGraphics);
      a();
    } catch (Exception exception) {
      e = -1;
    } 
    c = false;
    c = null;
  }
  
  protected void keyPressed(int paramInt) {
    byte b = a(paramInt);
    if (b == null)
      return; 
    if (b[b] > null)
      return; 
    if (b[b] < null)
      b[b] = false; 
    if (b[b] < 126)
      b[b] = (byte)(b[b] + 1); 
  }
  
  protected void keyReleased(int paramInt) {
    byte b = a(paramInt);
    if (b == null)
      return; 
    if (b[b] > null)
      b[b] = -b[b]; 
  }
  
  private static byte a(int paramInt) {
    Integer integer1 = new Integer(paramInt);
    Integer integer2;
    return (a == null) ? 0 : (((integer2 = (Integer)a.get(integer1)) != null) ? integer2.byteValue() : (((integer2 = (Integer)b.get(integer1)) != null) ? integer2.byteValue() : 0));
  }
  
  public static void e() {
    if (a != null && b != null)
      for (byte b = 0; b < m; b++) {
        a[b] = false;
        b[b] = false;
      }  
  }
  
  static void a(String paramString, int paramInt1, int paramInt2) {
    a(paramString);
    a = (RecordStore)a(0);
    a(1);
    f();
  }
  
  static final int a(int paramInt) {
    byte b;
    for (b = 0; paramInt >> b > 1; b++);
    return b;
  }
  
  static int a(int paramInt1, int paramInt2) {
    if (paramInt2 != paramInt1) {
      int i;
      if ((i = a.nextInt()) < 0)
        i = -i; 
      return paramInt1 + i % (paramInt2 - paramInt1);
    } 
    return paramInt2;
  }
  
  private static int d(int paramInt) {
    return paramInt * o / 360;
  }
  
  private static int e(int paramInt) {
    if (paramInt < 0)
      paramInt = -paramInt; 
    if ((paramInt &= c - 1) <= p)
      return a[paramInt]; 
    if (paramInt < q) {
      paramInt = q - paramInt;
      return -a[paramInt];
    } 
    if (paramInt <= r) {
      paramInt -= q;
      return -a[paramInt];
    } 
    paramInt = c - paramInt;
    return a[paramInt];
  }
  
  private static int f(int paramInt) {
    int i;
    if ((i = e(paramInt)) == 0)
      return Integer.MAX_VALUE; 
    paramInt = paramInt;
    return ((paramInt = e(p - paramInt)) << 8) / i;
  }
  
  private static int a(int paramInt1, int paramInt2, int paramInt3) {
    int i = 0;
    while (paramInt1 + 1 < paramInt2) {
      i = paramInt1 + paramInt2 >> 1;
      if (paramInt3 > f(i)) {
        paramInt1 = i;
        continue;
      } 
      paramInt2 = i;
    } 
    return (paramInt3 >= f(paramInt2)) ? paramInt2 : paramInt1;
  }
  
  static int b(int paramInt1, int paramInt2) {
    if (b == null) {
      b = (int[][])new int[n + 1];
      for (byte b = 0; b < n + 1; b++) {
        byte b1 = b;
        int j;
        b[b] = ((j = n) > 0) ? ((b1 > 0) ? a(0, p, b1 * n / j) : ((b1 == 0) ? 0 : a(r, c, b1 * n / j))) : ((j == 0) ? ((b1 > 0) ? p : ((b1 == 0) ? 0 : r)) : ((b1 > 0) ? a(p, q, b1 * n / j) : ((b1 == 0) ? q : a(q, r, b1 * n / j))));
      } 
    } 
    if (paramInt1 == 0)
      return (paramInt2 > 0) ? p : ((paramInt2 == 0) ? 0 : r); 
    if (paramInt1 > 0) {
      if (paramInt2 >= 0) {
        if (paramInt1 >= paramInt2) {
          int m = paramInt2 * n / paramInt1;
          return b[m];
        } 
        int k = paramInt1 * n / paramInt2;
        return p - b[k];
      } 
      paramInt2 = -paramInt2;
      if (paramInt1 >= paramInt2) {
        int k = paramInt2 * n / paramInt1;
        return c - b[k];
      } 
      int j = paramInt1 * n / paramInt2;
      return r + b[j];
    } 
    paramInt1 = -paramInt1;
    if (paramInt2 >= 0) {
      if (paramInt1 >= paramInt2) {
        int k = paramInt2 * n / paramInt1;
        return q - b[k];
      } 
      int j = paramInt1 * n / paramInt2;
      return p + b[j];
    } 
    paramInt2 = -paramInt2;
    if (paramInt1 >= paramInt2) {
      int j = paramInt2 * n / paramInt1;
      return q + b[j];
    } 
    int i = paramInt1 * n / paramInt2;
    return r - b[i];
  }
  
  static final int b(int paramInt) {
    return Math.abs(paramInt);
  }
  
  static final int c(int paramInt1, int paramInt2) {
    return Math.max(paramInt1, paramInt2);
  }
  
  static final int d(int paramInt1, int paramInt2) {
    return Math.min(paramInt1, paramInt2);
  }
  
  private static byte[] b(int paramInt) {
    // Byte code:
    //   0: iload_0
    //   1: invokestatic g : (I)I
    //   4: istore_0
    //   5: aconst_null
    //   6: astore_1
    //   7: getstatic f.e : Z
    //   10: ifeq -> 1089
    //   13: getstatic f.a : Ljava/io/InputStream;
    //   16: iload_0
    //   17: istore_3
    //   18: astore_2
    //   19: iload_3
    //   20: iconst_1
    //   21: iadd
    //   22: newarray byte
    //   24: astore #4
    //   26: aload_2
    //   27: aload #4
    //   29: iconst_0
    //   30: iload_3
    //   31: invokestatic a : (Ljava/io/InputStream;[BII)I
    //   34: pop
    //   35: iconst_0
    //   36: istore_2
    //   37: iconst_0
    //   38: istore_3
    //   39: iload_3
    //   40: iconst_4
    //   41: if_icmpge -> 67
    //   44: iload_2
    //   45: aload #4
    //   47: iload_3
    //   48: iconst_5
    //   49: iadd
    //   50: baload
    //   51: sipush #255
    //   54: iand
    //   55: iload_3
    //   56: iconst_3
    //   57: ishl
    //   58: ishl
    //   59: iadd
    //   60: istore_2
    //   61: iinc #3, 1
    //   64: goto -> 39
    //   67: aload #4
    //   69: iconst_0
    //   70: baload
    //   71: sipush #255
    //   74: iand
    //   75: dup
    //   76: istore_3
    //   77: bipush #45
    //   79: idiv
    //   80: istore #6
    //   82: iload_3
    //   83: bipush #45
    //   85: irem
    //   86: dup
    //   87: istore_3
    //   88: bipush #9
    //   90: idiv
    //   91: istore #5
    //   93: iload_3
    //   94: bipush #9
    //   96: irem
    //   97: istore_3
    //   98: sipush #1846
    //   101: sipush #768
    //   104: iload_3
    //   105: iload #5
    //   107: iadd
    //   108: ishl
    //   109: iadd
    //   110: istore #7
    //   112: iload_2
    //   113: newarray byte
    //   115: putstatic f.f : [B
    //   118: iload #7
    //   120: newarray short
    //   122: putstatic f.b : [S
    //   125: iload #7
    //   127: iconst_1
    //   128: ishl
    //   129: iload_3
    //   130: iload #5
    //   132: iload #6
    //   134: aload #4
    //   136: iload_2
    //   137: istore #7
    //   139: astore #6
    //   141: istore #5
    //   143: istore #4
    //   145: istore_3
    //   146: istore_2
    //   147: sipush #1846
    //   150: sipush #768
    //   153: iload_3
    //   154: iload #4
    //   156: iadd
    //   157: ishl
    //   158: iadd
    //   159: istore #8
    //   161: getstatic f.b : [S
    //   164: astore #9
    //   166: iconst_0
    //   167: istore #10
    //   169: iconst_0
    //   170: istore #11
    //   172: iconst_0
    //   173: istore #12
    //   175: iconst_1
    //   176: istore #13
    //   178: iconst_1
    //   179: istore #14
    //   181: iconst_1
    //   182: istore #15
    //   184: iconst_1
    //   185: istore #16
    //   187: iconst_0
    //   188: istore #17
    //   190: iconst_1
    //   191: iload #5
    //   193: ishl
    //   194: iconst_1
    //   195: isub
    //   196: istore #5
    //   198: iconst_1
    //   199: iload #4
    //   201: ishl
    //   202: iconst_1
    //   203: isub
    //   204: istore #4
    //   206: iconst_0
    //   207: istore #18
    //   209: iload_2
    //   210: iload #8
    //   212: iconst_1
    //   213: ishl
    //   214: if_icmplt -> 1058
    //   217: iconst_0
    //   218: istore_2
    //   219: iload_2
    //   220: iload #8
    //   222: if_icmpge -> 238
    //   225: aload #9
    //   227: iload_2
    //   228: sipush #1024
    //   231: sastore
    //   232: iinc #2, 1
    //   235: goto -> 219
    //   238: aload #6
    //   240: aload #6
    //   242: arraylength
    //   243: istore #35
    //   245: dup
    //   246: astore_2
    //   247: putstatic f.e : [B
    //   250: iload #35
    //   252: putstatic f.x : I
    //   255: bipush #13
    //   257: putstatic f.y : I
    //   260: lconst_0
    //   261: putstatic f.e : J
    //   264: ldc2_w 4294967295
    //   267: putstatic f.d : J
    //   270: aload_2
    //   271: getstatic f.x : I
    //   274: iconst_1
    //   275: isub
    //   276: iconst_m1
    //   277: bastore
    //   278: iconst_0
    //   279: istore #36
    //   281: iload #36
    //   283: iconst_5
    //   284: if_icmpge -> 321
    //   287: getstatic f.e : J
    //   290: bipush #8
    //   292: lshl
    //   293: getstatic f.e : [B
    //   296: getstatic f.y : I
    //   299: dup
    //   300: iconst_1
    //   301: iadd
    //   302: putstatic f.y : I
    //   305: baload
    //   306: sipush #255
    //   309: iand
    //   310: i2l
    //   311: lor
    //   312: putstatic f.e : J
    //   315: iinc #36, 1
    //   318: goto -> 281
    //   321: iload #17
    //   323: iload #7
    //   325: if_icmpge -> 1058
    //   328: iload #17
    //   330: iload #5
    //   332: iand
    //   333: istore_2
    //   334: iconst_0
    //   335: iload #10
    //   337: iconst_4
    //   338: ishl
    //   339: iadd
    //   340: iload_2
    //   341: iadd
    //   342: invokestatic h : (I)I
    //   345: ifne -> 575
    //   348: sipush #1846
    //   351: sipush #768
    //   354: iload #17
    //   356: iload #4
    //   358: iand
    //   359: iload_3
    //   360: ishl
    //   361: iload #12
    //   363: sipush #255
    //   366: iand
    //   367: bipush #8
    //   369: iload_3
    //   370: isub
    //   371: ishr
    //   372: iadd
    //   373: imul
    //   374: iadd
    //   375: istore #6
    //   377: iload #10
    //   379: iconst_4
    //   380: if_icmpge -> 389
    //   383: iconst_0
    //   384: istore #10
    //   386: goto -> 405
    //   389: iload #10
    //   391: bipush #10
    //   393: if_icmpge -> 402
    //   396: iinc #10, -3
    //   399: goto -> 405
    //   402: iinc #10, -6
    //   405: iload #11
    //   407: ifeq -> 525
    //   410: getstatic f.f : [B
    //   413: iload #17
    //   415: iload #13
    //   417: isub
    //   418: baload
    //   419: istore_2
    //   420: iload #6
    //   422: iload_2
    //   423: istore #35
    //   425: istore_2
    //   426: iconst_1
    //   427: istore #36
    //   429: iload #35
    //   431: bipush #7
    //   433: ishr
    //   434: iconst_1
    //   435: iand
    //   436: istore #38
    //   438: iload #35
    //   440: iconst_1
    //   441: ishl
    //   442: i2b
    //   443: istore #35
    //   445: iload_2
    //   446: iload #38
    //   448: iconst_1
    //   449: iadd
    //   450: bipush #8
    //   452: ishl
    //   453: iadd
    //   454: iload #36
    //   456: iadd
    //   457: invokestatic h : (I)I
    //   460: istore #37
    //   462: iload #36
    //   464: iconst_1
    //   465: ishl
    //   466: iload #37
    //   468: ior
    //   469: istore #36
    //   471: iload #38
    //   473: iload #37
    //   475: if_icmpeq -> 503
    //   478: iload #36
    //   480: sipush #256
    //   483: if_icmpge -> 511
    //   486: iload #36
    //   488: iconst_1
    //   489: ishl
    //   490: iload_2
    //   491: iload #36
    //   493: iadd
    //   494: invokestatic h : (I)I
    //   497: ior
    //   498: istore #36
    //   500: goto -> 478
    //   503: iload #36
    //   505: sipush #256
    //   508: if_icmplt -> 429
    //   511: iload #36
    //   513: sipush #255
    //   516: iand
    //   517: istore #12
    //   519: iconst_0
    //   520: istore #11
    //   522: goto -> 560
    //   525: iload #6
    //   527: istore_2
    //   528: iconst_1
    //   529: istore #35
    //   531: iload #35
    //   533: iconst_1
    //   534: ishl
    //   535: iload_2
    //   536: iload #35
    //   538: iadd
    //   539: invokestatic h : (I)I
    //   542: ior
    //   543: dup
    //   544: istore #35
    //   546: sipush #256
    //   549: if_icmplt -> 531
    //   552: iload #35
    //   554: sipush #255
    //   557: iand
    //   558: istore #12
    //   560: getstatic f.f : [B
    //   563: iload #17
    //   565: iinc #17, 1
    //   568: iload #12
    //   570: i2b
    //   571: bastore
    //   572: goto -> 321
    //   575: iconst_1
    //   576: istore #11
    //   578: iload #10
    //   580: sipush #192
    //   583: iadd
    //   584: invokestatic h : (I)I
    //   587: iconst_1
    //   588: if_icmpne -> 751
    //   591: iload #10
    //   593: sipush #204
    //   596: iadd
    //   597: invokestatic h : (I)I
    //   600: ifne -> 665
    //   603: sipush #240
    //   606: iload #10
    //   608: iconst_4
    //   609: ishl
    //   610: iadd
    //   611: iload_2
    //   612: iadd
    //   613: invokestatic h : (I)I
    //   616: ifne -> 723
    //   619: iload #10
    //   621: bipush #7
    //   623: if_icmpge -> 631
    //   626: bipush #9
    //   628: goto -> 633
    //   631: bipush #11
    //   633: istore #10
    //   635: getstatic f.f : [B
    //   638: iload #17
    //   640: iload #13
    //   642: isub
    //   643: baload
    //   644: sipush #255
    //   647: iand
    //   648: istore #12
    //   650: getstatic f.f : [B
    //   653: iload #17
    //   655: iinc #17, 1
    //   658: iload #12
    //   660: i2b
    //   661: bastore
    //   662: goto -> 321
    //   665: iload #10
    //   667: sipush #216
    //   670: iadd
    //   671: invokestatic h : (I)I
    //   674: ifne -> 684
    //   677: iload #14
    //   679: istore #6
    //   681: goto -> 715
    //   684: iload #10
    //   686: sipush #228
    //   689: iadd
    //   690: invokestatic h : (I)I
    //   693: ifne -> 703
    //   696: iload #15
    //   698: istore #6
    //   700: goto -> 711
    //   703: iload #16
    //   705: istore #6
    //   707: iload #15
    //   709: istore #16
    //   711: iload #14
    //   713: istore #15
    //   715: iload #13
    //   717: istore #14
    //   719: iload #6
    //   721: istore #13
    //   723: sipush #1332
    //   726: iload_2
    //   727: invokestatic f : (II)I
    //   730: istore #18
    //   732: iload #10
    //   734: bipush #7
    //   736: if_icmpge -> 744
    //   739: bipush #8
    //   741: goto -> 746
    //   744: bipush #11
    //   746: istore #10
    //   748: goto -> 1010
    //   751: iload #15
    //   753: istore #16
    //   755: iload #14
    //   757: istore #15
    //   759: iload #13
    //   761: istore #14
    //   763: iload #10
    //   765: bipush #7
    //   767: if_icmpge -> 775
    //   770: bipush #7
    //   772: goto -> 777
    //   775: bipush #10
    //   777: istore #10
    //   779: sipush #818
    //   782: iload_2
    //   783: invokestatic f : (II)I
    //   786: istore #18
    //   788: sipush #432
    //   791: iload #18
    //   793: iconst_4
    //   794: if_icmpge -> 802
    //   797: iload #18
    //   799: goto -> 803
    //   802: iconst_3
    //   803: bipush #6
    //   805: ishl
    //   806: iadd
    //   807: bipush #6
    //   809: invokestatic e : (II)I
    //   812: dup
    //   813: istore #6
    //   815: iconst_4
    //   816: if_icmplt -> 1003
    //   819: iload #6
    //   821: iconst_1
    //   822: ishr
    //   823: iconst_1
    //   824: isub
    //   825: istore_2
    //   826: iconst_2
    //   827: iload #6
    //   829: iconst_1
    //   830: iand
    //   831: ior
    //   832: iload_2
    //   833: ishl
    //   834: istore #13
    //   836: iload #6
    //   838: bipush #14
    //   840: if_icmpge -> 866
    //   843: iload #13
    //   845: iload #13
    //   847: sipush #688
    //   850: iadd
    //   851: iload #6
    //   853: isub
    //   854: iconst_1
    //   855: isub
    //   856: iload_2
    //   857: invokestatic g : (II)I
    //   860: iadd
    //   861: istore #13
    //   863: goto -> 1007
    //   866: iload #13
    //   868: iload_2
    //   869: iconst_4
    //   870: isub
    //   871: istore_2
    //   872: getstatic f.d : J
    //   875: lstore #35
    //   877: getstatic f.e : J
    //   880: lstore #37
    //   882: iconst_0
    //   883: istore #6
    //   885: iload_2
    //   886: istore_2
    //   887: iload_2
    //   888: ifle -> 972
    //   891: lload #35
    //   893: iconst_1
    //   894: lshr
    //   895: lstore #35
    //   897: iload #6
    //   899: iconst_1
    //   900: ishl
    //   901: istore #6
    //   903: lload #37
    //   905: lload #35
    //   907: lcmp
    //   908: iflt -> 924
    //   911: lload #37
    //   913: lload #35
    //   915: lsub
    //   916: lstore #37
    //   918: iload #6
    //   920: iconst_1
    //   921: ior
    //   922: istore #6
    //   924: lload #35
    //   926: ldc2_w 16777216
    //   929: lcmp
    //   930: ifge -> 966
    //   933: lload #35
    //   935: bipush #8
    //   937: lshl
    //   938: lstore #35
    //   940: lload #37
    //   942: bipush #8
    //   944: lshl
    //   945: getstatic f.e : [B
    //   948: getstatic f.y : I
    //   951: dup
    //   952: iconst_1
    //   953: iadd
    //   954: putstatic f.y : I
    //   957: baload
    //   958: sipush #255
    //   961: iand
    //   962: i2l
    //   963: lor
    //   964: lstore #37
    //   966: iinc #2, -1
    //   969: goto -> 887
    //   972: lload #35
    //   974: putstatic f.d : J
    //   977: lload #37
    //   979: putstatic f.e : J
    //   982: iload #6
    //   984: iconst_4
    //   985: ishl
    //   986: iadd
    //   987: dup
    //   988: istore #13
    //   990: sipush #802
    //   993: iconst_4
    //   994: invokestatic g : (II)I
    //   997: iadd
    //   998: istore #13
    //   1000: goto -> 1007
    //   1003: iload #6
    //   1005: istore #13
    //   1007: iinc #13, 1
    //   1010: iinc #18, 2
    //   1013: getstatic f.f : [B
    //   1016: iload #17
    //   1018: iload #13
    //   1020: isub
    //   1021: baload
    //   1022: sipush #255
    //   1025: iand
    //   1026: istore #12
    //   1028: getstatic f.f : [B
    //   1031: iload #17
    //   1033: iinc #17, 1
    //   1036: iload #12
    //   1038: i2b
    //   1039: bastore
    //   1040: iinc #18, -1
    //   1043: iload #18
    //   1045: ifle -> 321
    //   1048: iload #17
    //   1050: iload #7
    //   1052: if_icmplt -> 1013
    //   1055: goto -> 321
    //   1058: aconst_null
    //   1059: putstatic f.b : [S
    //   1062: aconst_null
    //   1063: putstatic f.e : [B
    //   1066: getstatic f.v : I
    //   1069: iload_0
    //   1070: iadd
    //   1071: putstatic f.v : I
    //   1074: getstatic f.f : [B
    //   1077: astore_1
    //   1078: aconst_null
    //   1079: putstatic f.f : [B
    //   1082: goto -> 1101
    //   1085: pop
    //   1086: goto -> 1101
    //   1089: iload_0
    //   1090: newarray byte
    //   1092: dup
    //   1093: astore_1
    //   1094: iconst_0
    //   1095: aload_1
    //   1096: arraylength
    //   1097: invokestatic a : ([BII)I
    //   1100: pop
    //   1101: aload_1
    //   1102: areturn
    // Exception table:
    //   from	to	target	type
    //   13	1082	1085	java/lang/Exception
  }
  
  private static void k() {
    // Byte code:
    //   0: getstatic f.w : I
    //   3: getstatic f.b : S
    //   6: iconst_1
    //   7: isub
    //   8: if_icmpne -> 26
    //   11: getstatic f.a : S
    //   14: getstatic f.a : [S
    //   17: getstatic f.w : I
    //   20: saload
    //   21: isub
    //   22: istore_0
    //   23: goto -> 44
    //   26: getstatic f.a : [S
    //   29: getstatic f.w : I
    //   32: iconst_1
    //   33: iadd
    //   34: saload
    //   35: getstatic f.a : [S
    //   38: getstatic f.w : I
    //   41: saload
    //   42: isub
    //   43: istore_0
    //   44: iload_0
    //   45: iconst_1
    //   46: iadd
    //   47: newarray int
    //   49: putstatic f.c : [I
    //   52: iconst_0
    //   53: istore_1
    //   54: iload_1
    //   55: iload_0
    //   56: iconst_1
    //   57: iadd
    //   58: if_icmpge -> 112
    //   61: getstatic f.c : [I
    //   64: iload_1
    //   65: invokestatic c : ()I
    //   68: sipush #255
    //   71: iand
    //   72: invokestatic c : ()I
    //   75: sipush #255
    //   78: iand
    //   79: bipush #8
    //   81: ishl
    //   82: ior
    //   83: invokestatic c : ()I
    //   86: sipush #255
    //   89: iand
    //   90: bipush #16
    //   92: ishl
    //   93: invokestatic c : ()I
    //   96: sipush #255
    //   99: iand
    //   100: bipush #24
    //   102: ishl
    //   103: ior
    //   104: ior
    //   105: iastore
    //   106: iinc #1, 1
    //   109: goto -> 54
    //   112: return
  }
  
  static final void a(String paramString) {
    paramString = paramString;
    t = 1;
    boolean bool = false;
    String str = null;
    str = paramString;
    if (a == null || str == null || str.compareTo((String)a) != 0) {
      f();
      a = (RecordStore)str;
      c = null;
      u = 0;
      a = (RecordStore)a((String)a);
      a = (short)d();
      a = (RecordStore)new short[b = (short)d()];
      for (byte b = 0; b < b; b++)
        a[b] = (short)d(); 
      w = 0;
      k();
    } 
  }
  
  private static InputStream a(String paramString) {
    InputStream inputStream = null;
    if (t == 3) {
      inputStream = new ByteArrayInputStream((byte[])c, u, c.length - u);
    } else if (t != 2 && t == 1) {
      paramString = paramString;
      InputStream inputStream1 = "".getClass().getResourceAsStream(paramString);
    } 
    return inputStream;
  }
  
  static final void f() {
    l();
    if (t == 3)
      c = null; 
  }
  
  private static final void l() {
    if (a != null) {
      try {
        a.close();
      } catch (Exception exception) {}
      a = null;
    } 
    v = 0;
  }
  
  private static int g(int paramInt) {
    int i;
    for (i = b - 1; i >= 0 && a[i] > paramInt; i--);
    if (w != i) {
      w = i;
      f();
      if (w == 0) {
        RecordStore recordStore = a;
        a = null;
        a((String)recordStore);
      } else {
        a = (RecordStore)a(a + "." + w);
        k();
      } 
    } else if (a == null) {
      if (w == 0) {
        RecordStore recordStore = a;
        a = null;
        a((String)recordStore);
      } else {
        a = (RecordStore)a(a + "." + w);
      } 
    } 
    paramInt -= a[w];
    Image image = c[paramInt];
    paramInt = c[paramInt + 1] - c[paramInt];
    image = image;
    if (v != image) {
      int j;
      if (v > image) {
        l();
        if (w == 0) {
          a = (RecordStore)a((String)a);
        } else {
          a = (RecordStore)a(a + "." + w);
        } 
      } else {
        j = image - v;
      } 
      h(j);
    } 
    e = false;
    if (paramInt > 0) {
      g(c() & 0xFF);
      paramInt--;
    } 
    return paramInt;
  }
  
  private static void g(int paramInt) {
    if ((d = paramInt) >= 127) {
      d -= 127;
      e = true;
    } 
  }
  
  static final byte[] a(int paramInt) {
    return b(paramInt);
  }
  
  private static void h(int paramInt) {
    if (paramInt == 0)
      return; 
    if (t == 3) {
      v += paramInt;
      try {
        while (paramInt > 0)
          paramInt = (int)(paramInt - a.skip(paramInt)); 
        return;
      } catch (Exception exception) {
        return;
      } 
    } 
    if (d == null)
      d = (int[])new byte[256]; 
    while (paramInt > 256) {
      a((byte[])d, 0, 256);
      paramInt -= 256;
    } 
    if (paramInt > 0)
      a((byte[])d, 0, paramInt); 
  }
  
  private static int c() {
    int i = 0;
    try {
      i = a.read();
    } catch (Exception exception) {}
    v++;
    return i;
  }
  
  private static int d() {
    return c() & 0xFF | (c() & 0xFF) << 8;
  }
  
  private static int a(byte[] paramArrayOfbyte, int paramInt1, int paramInt2) {
    paramInt1 = 0;
    int i = paramInt2;
    int j = 0;
    try {
      while (i > 0) {
        j = a.read(paramArrayOfbyte, paramInt1, i);
        i -= j;
        paramInt1 += j;
      } 
    } catch (Exception exception) {}
    v += paramInt2;
    return paramInt2;
  }
  
  static final Object a(int paramInt) {
    Object object;
    g(paramInt = paramInt);
    z = 0;
    if (e != null) {
      byte[] arrayOfByte = b(paramInt = paramInt);
      ByteArrayInputStream byteArrayInputStream;
      object = a(byteArrayInputStream = new ByteArrayInputStream(arrayOfByte));
    } else {
      object = a((InputStream)a);
      v += z;
    } 
    return object;
  }
  
  static void b(String paramString) {
    if (a == null) {
      RecordStore recordStore = a;
      a = (RecordStore)a(paramString);
      int i;
      a = (RecordStore)new byte[i = c()][];
      for (byte b = 0; b < i; b++) {
        int j = c();
        a[b] = (RecordStore)new byte[j];
        a((byte[])a[b], 0, j);
      } 
      try {
        a.close();
      } catch (Exception exception) {}
      a = recordStore;
    } 
  }
  
  static String a(int paramInt) {
    if (paramInt >= a.length)
      return ""; 
    try {
      return new String((byte[])a[paramInt], "UTF-8");
    } catch (Exception exception) {
      return "";
    } 
  }
  
  private static int h(int paramInt) {
    // Byte code:
    //   0: getstatic f.d : J
    //   3: bipush #11
    //   5: lshr
    //   6: getstatic f.b : [S
    //   9: iload_0
    //   10: saload
    //   11: i2l
    //   12: lmul
    //   13: lstore_1
    //   14: getstatic f.e : J
    //   17: lload_1
    //   18: lcmp
    //   19: ifge -> 95
    //   22: lload_1
    //   23: putstatic f.d : J
    //   26: getstatic f.b : [S
    //   29: iload_0
    //   30: dup2
    //   31: saload
    //   32: sipush #2048
    //   35: getstatic f.b : [S
    //   38: iload_0
    //   39: saload
    //   40: isub
    //   41: iconst_5
    //   42: ishr
    //   43: iadd
    //   44: i2s
    //   45: sastore
    //   46: getstatic f.d : J
    //   49: ldc2_w 16777216
    //   52: lcmp
    //   53: ifge -> 93
    //   56: getstatic f.e : J
    //   59: bipush #8
    //   61: lshl
    //   62: getstatic f.e : [B
    //   65: getstatic f.y : I
    //   68: dup
    //   69: iconst_1
    //   70: iadd
    //   71: putstatic f.y : I
    //   74: baload
    //   75: sipush #255
    //   78: iand
    //   79: i2l
    //   80: lor
    //   81: putstatic f.e : J
    //   84: getstatic f.d : J
    //   87: bipush #8
    //   89: lshl
    //   90: putstatic f.d : J
    //   93: iconst_0
    //   94: ireturn
    //   95: getstatic f.d : J
    //   98: lload_1
    //   99: lsub
    //   100: putstatic f.d : J
    //   103: getstatic f.e : J
    //   106: lload_1
    //   107: lsub
    //   108: putstatic f.e : J
    //   111: getstatic f.b : [S
    //   114: iload_0
    //   115: dup2
    //   116: saload
    //   117: getstatic f.b : [S
    //   120: iload_0
    //   121: saload
    //   122: iconst_5
    //   123: ishr
    //   124: isub
    //   125: i2s
    //   126: sastore
    //   127: getstatic f.d : J
    //   130: ldc2_w 16777216
    //   133: lcmp
    //   134: ifge -> 174
    //   137: getstatic f.e : J
    //   140: bipush #8
    //   142: lshl
    //   143: getstatic f.e : [B
    //   146: getstatic f.y : I
    //   149: dup
    //   150: iconst_1
    //   151: iadd
    //   152: putstatic f.y : I
    //   155: baload
    //   156: sipush #255
    //   159: iand
    //   160: i2l
    //   161: lor
    //   162: putstatic f.e : J
    //   165: getstatic f.d : J
    //   168: bipush #8
    //   170: lshl
    //   171: putstatic f.d : J
    //   174: iconst_1
    //   175: ireturn
  }
  
  private static int e(int paramInt1, int paramInt2) {
    int i = 1;
    for (int j = paramInt2; j > 0; j--)
      i = (i << 1) + h(paramInt1 + i); 
    return i - (1 << paramInt2);
  }
  
  private static int f(int paramInt1, int paramInt2) {
    return (h(paramInt1) == 0) ? e(paramInt1 + 2 + (paramInt2 << 3), 3) : ((h(paramInt1 + 1) == 0) ? (8 + e(paramInt1 + 130 + (paramInt2 << 3), 3)) : (16 + e(paramInt1 + 258, 8)));
  }
  
  private static int g(int paramInt1, int paramInt2) {
    int i = 1;
    int j = 0;
    for (byte b = 0; b < paramInt2; b++) {
      int k = h(paramInt1 + i);
      i = (i << 1) + k;
      j |= k << b;
    } 
    return j;
  }
  
  static final void a(Graphics paramGraphics) {
    if (paramGraphics == null) {
      a = (RecordStore)b;
      return;
    } 
    a = (RecordStore)paramGraphics;
  }
  
  static final int a() {
    return f;
  }
  
  static final int b() {
    return g;
  }
  
  static final void g() {}
  
  static final void a(int paramInt) {
    a.setColor(paramInt);
  }
  
  private static void a(int paramInt1, int paramInt2, int paramInt3) {
    a.setColor(0xFF000000 | paramInt1 << 16 | paramInt2 << 8 | paramInt3);
  }
  
  static final void a(int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    b((Graphics)a, 0, 0, paramInt3, paramInt4);
  }
  
  static final int a(Graphics paramGraphics) {
    return paramGraphics.getClipX();
  }
  
  static final int b(Graphics paramGraphics) {
    return paramGraphics.getClipY();
  }
  
  static final int c(Graphics paramGraphics) {
    return paramGraphics.getClipWidth();
  }
  
  static final int d(Graphics paramGraphics) {
    return paramGraphics.getClipHeight();
  }
  
  static final void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    paramGraphics.clipRect(paramInt1, paramInt2, paramInt3, paramInt4);
  }
  
  static final void b(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    paramGraphics.setClip(paramInt1, paramInt2, paramInt3, paramInt4);
  }
  
  static final boolean a(Graphics paramGraphics) {
    return (paramGraphics != null);
  }
  
  private static void c(int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    c((Graphics)a, paramInt1, paramInt2, paramInt3, paramInt4);
  }
  
  static final void c(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    paramGraphics.drawLine(paramInt1, paramInt2, paramInt3, paramInt4);
  }
  
  static final void d(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    paramGraphics.fillRect(paramInt1, paramInt2, paramInt3, paramInt4);
  }
  
  static final void b(int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    e((Graphics)a, paramInt1, paramInt2, paramInt3, paramInt4);
  }
  
  static final void e(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    paramGraphics.drawRect(paramInt1, paramInt2, paramInt3, paramInt4);
  }
  
  static final void a(int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6) {
    int i = paramInt6;
    paramInt6 = paramInt5;
    paramInt5 = paramInt4;
    paramInt4 = paramInt3;
    paramInt3 = paramInt2;
    paramInt2 = paramInt1;
    RecordStore recordStore;
    (recordStore = a).fillArc(paramInt2, paramInt3, paramInt4, paramInt5, paramInt6, i);
  }
  
  static final void b(int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6) {
    int i = paramInt6;
    paramInt6 = paramInt5;
    paramInt5 = paramInt4;
    paramInt4 = paramInt3;
    paramInt3 = paramInt2;
    paramInt2 = paramInt1;
    RecordStore recordStore;
    (recordStore = a).drawArc(paramInt2, paramInt3, paramInt4, paramInt5, paramInt6, i);
  }
  
  static final void a(String paramString, int paramInt1, int paramInt2, int paramInt3) {
    if (((paramInt3 = 0) & 0x2) != 0)
      paramInt3 = (paramInt3 &= 0xFFFFFFFD) | 0x40; 
    paramInt3 = paramInt3;
    try {
      a.drawString(paramString, paramInt1, paramInt2, paramInt3);
      return;
    } catch (Exception exception) {
      return;
    } 
  }
  
  static final void a(Graphics paramGraphics, Image paramImage, int paramInt1, int paramInt2, int paramInt3) {
    boolean bool = true;
    paramInt3 = 20;
    paramInt2 = paramInt2;
    paramInt1 = paramInt1;
    paramImage = paramImage;
    Graphics graphics = paramGraphics;
    try {
      graphics.drawImage(paramImage, paramInt1, paramInt2, paramInt3);
      return;
    } catch (Exception exception) {
      return;
    } 
  }
  
  static final Image a(int[] paramArrayOfint, int paramInt1, int paramInt2, boolean paramBoolean) {
    Image image = null;
    return image = Image.createRGBImage(paramArrayOfint, paramInt1, paramInt2, paramBoolean);
  }
  
  static final void a(Graphics paramGraphics, int[] paramArrayOfint, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6, boolean paramBoolean) {
    a(paramGraphics, paramArrayOfint, paramInt1, paramInt2, paramInt3, paramInt4, paramInt5, paramInt6, paramBoolean, true, 0);
  }
  
  static final void a(Graphics paramGraphics, int[] paramArrayOfint, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6, boolean paramBoolean1, boolean paramBoolean2, int paramInt7) {
    byte b2 = -1;
    paramInt7 = paramInt7;
    paramBoolean2 = paramBoolean2;
    paramBoolean1 = paramBoolean1;
    paramInt6 = paramInt6;
    paramInt5 = paramInt5;
    paramInt4 = paramInt4;
    paramInt3 = paramInt3;
    paramInt2 = paramInt2;
    paramInt1 = paramInt1;
    paramArrayOfint = paramArrayOfint;
    byte b1 = 1;
    b1 = -1;
    int i = paramInt7;
    boolean bool = paramBoolean2;
    paramBoolean1 = paramBoolean1;
    paramInt6 = paramInt6;
    paramInt5 = paramInt5;
    paramInt4 = paramInt4;
    paramInt3 = paramInt3;
    paramInt2 = paramInt2;
    paramInt1 = paramInt1;
    paramArrayOfint = paramArrayOfint;
    Graphics graphics2 = paramGraphics;
    Graphics graphics1 = graphics2;
    if (i != 0) {
      if ((i & 0x4) != 0) {
        paramInt2 = paramInt5;
        paramInt5 = paramInt6;
        paramInt6 = paramInt2;
        paramInt2 = paramInt5;
      } 
      paramArrayOfint = d.a(paramArrayOfint, paramInt5, paramInt6, i);
    } 
    graphics1.drawRGB(paramArrayOfint, paramInt1, paramInt2, paramInt3, paramInt4, paramInt5, paramInt6, paramBoolean1);
  }
  
  static byte a(byte[] paramArrayOfbyte, int paramInt) {
    return paramArrayOfbyte[paramInt];
  }
  
  static short a(byte[] paramArrayOfbyte, int paramInt) {
    return (short)(paramArrayOfbyte[paramInt++] & 0xFF | (paramArrayOfbyte[paramInt] & 0xFF) << 8);
  }
  
  private static Object a(InputStream paramInputStream) {
    // Byte code:
    //   0: aconst_null
    //   1: astore_1
    //   2: aload_0
    //   3: invokestatic a : (Ljava/io/InputStream;)I
    //   6: dup
    //   7: istore_2
    //   8: iconst_4
    //   9: ishr
    //   10: istore_3
    //   11: iload_2
    //   12: bipush #7
    //   14: iand
    //   15: istore #4
    //   17: iload_2
    //   18: bipush #8
    //   20: iand
    //   21: ifeq -> 32
    //   24: aload_0
    //   25: invokestatic b : (Ljava/io/InputStream;)I
    //   28: istore_2
    //   29: goto -> 37
    //   32: aload_0
    //   33: invokestatic a : (Ljava/io/InputStream;)I
    //   36: istore_2
    //   37: iload #4
    //   39: tableswitch default -> 241, 0 -> 64, 1 -> 97, 2 -> 156
    //   64: iload_2
    //   65: newarray byte
    //   67: astore #4
    //   69: iconst_0
    //   70: istore_3
    //   71: iload_3
    //   72: iload_2
    //   73: if_icmpge -> 91
    //   76: aload #4
    //   78: iload_3
    //   79: aload_0
    //   80: invokestatic a : (Ljava/io/InputStream;)I
    //   83: i2b
    //   84: bastore
    //   85: iinc #3, 1
    //   88: goto -> 71
    //   91: aload #4
    //   93: astore_1
    //   94: goto -> 400
    //   97: iload_2
    //   98: newarray short
    //   100: astore #4
    //   102: iload_3
    //   103: ifne -> 128
    //   106: iconst_0
    //   107: istore_3
    //   108: iload_3
    //   109: iload_2
    //   110: if_icmpge -> 150
    //   113: aload #4
    //   115: iload_3
    //   116: aload_0
    //   117: invokestatic a : (Ljava/io/InputStream;)I
    //   120: i2b
    //   121: sastore
    //   122: iinc #3, 1
    //   125: goto -> 108
    //   128: iconst_0
    //   129: istore_3
    //   130: iload_3
    //   131: iload_2
    //   132: if_icmpge -> 150
    //   135: aload #4
    //   137: iload_3
    //   138: aload_0
    //   139: invokestatic b : (Ljava/io/InputStream;)I
    //   142: i2s
    //   143: sastore
    //   144: iinc #3, 1
    //   147: goto -> 130
    //   150: aload #4
    //   152: astore_1
    //   153: goto -> 400
    //   156: iload_2
    //   157: newarray int
    //   159: astore #4
    //   161: iload_3
    //   162: ifne -> 187
    //   165: iconst_0
    //   166: istore_3
    //   167: iload_3
    //   168: iload_2
    //   169: if_icmpge -> 235
    //   172: aload #4
    //   174: iload_3
    //   175: aload_0
    //   176: invokestatic a : (Ljava/io/InputStream;)I
    //   179: i2b
    //   180: iastore
    //   181: iinc #3, 1
    //   184: goto -> 167
    //   187: iload_3
    //   188: iconst_1
    //   189: if_icmpne -> 214
    //   192: iconst_0
    //   193: istore_3
    //   194: iload_3
    //   195: iload_2
    //   196: if_icmpge -> 235
    //   199: aload #4
    //   201: iload_3
    //   202: aload_0
    //   203: invokestatic b : (Ljava/io/InputStream;)I
    //   206: i2s
    //   207: iastore
    //   208: iinc #3, 1
    //   211: goto -> 194
    //   214: iconst_0
    //   215: istore_3
    //   216: iload_3
    //   217: iload_2
    //   218: if_icmpge -> 235
    //   221: aload #4
    //   223: iload_3
    //   224: aload_0
    //   225: invokestatic c : (Ljava/io/InputStream;)I
    //   228: iastore
    //   229: iinc #3, 1
    //   232: goto -> 216
    //   235: aload #4
    //   237: astore_1
    //   238: goto -> 400
    //   241: iload #4
    //   243: iconst_3
    //   244: iand
    //   245: dup
    //   246: istore #4
    //   248: lookupswitch default -> 342, 0 -> 276, 1 -> 309
    //   276: iload_3
    //   277: iconst_2
    //   278: if_icmpne -> 295
    //   281: iload_2
    //   282: anewarray [B
    //   285: dup
    //   286: astore_3
    //   287: checkcast [Ljava/lang/Object;
    //   290: astore #4
    //   292: goto -> 372
    //   295: iload_2
    //   296: anewarray [[B
    //   299: dup
    //   300: astore_3
    //   301: checkcast [Ljava/lang/Object;
    //   304: astore #4
    //   306: goto -> 372
    //   309: iload_3
    //   310: iconst_2
    //   311: if_icmpne -> 328
    //   314: iload_2
    //   315: anewarray [S
    //   318: dup
    //   319: astore_3
    //   320: checkcast [Ljava/lang/Object;
    //   323: astore #4
    //   325: goto -> 372
    //   328: iload_2
    //   329: anewarray [[S
    //   332: dup
    //   333: astore_3
    //   334: checkcast [Ljava/lang/Object;
    //   337: astore #4
    //   339: goto -> 372
    //   342: iload_3
    //   343: iconst_2
    //   344: if_icmpne -> 361
    //   347: iload_2
    //   348: anewarray [I
    //   351: dup
    //   352: astore_3
    //   353: checkcast [Ljava/lang/Object;
    //   356: astore #4
    //   358: goto -> 372
    //   361: iload_2
    //   362: anewarray [[I
    //   365: dup
    //   366: astore_3
    //   367: checkcast [Ljava/lang/Object;
    //   370: astore #4
    //   372: iconst_0
    //   373: istore_3
    //   374: iload_3
    //   375: iload_2
    //   376: if_icmpge -> 393
    //   379: aload #4
    //   381: iload_3
    //   382: aload_0
    //   383: invokestatic a : (Ljava/io/InputStream;)Ljava/lang/Object;
    //   386: aastore
    //   387: iinc #3, 1
    //   390: goto -> 374
    //   393: aload #4
    //   395: astore_1
    //   396: goto -> 400
    //   399: pop
    //   400: aload_1
    //   401: areturn
    // Exception table:
    //   from	to	target	type
    //   2	396	399	java/lang/Exception
  }
  
  private static int a(InputStream paramInputStream) {
    int i;
    if ((i = paramInputStream.read()) >= 0)
      z++; 
    return i;
  }
  
  private static int b(InputStream paramInputStream) {
    return a(paramInputStream) & 0xFF | (a(paramInputStream) & 0xFF) << 8;
  }
  
  private static int c(InputStream paramInputStream) {
    return a(paramInputStream) & 0xFF | (a(paramInputStream) & 0xFF) << 8 | (a(paramInputStream) & 0xFF) << 16 | (a(paramInputStream) & 0xFF) << 24;
  }
  
  private static int a(InputStream paramInputStream, byte[] paramArrayOfbyte, int paramInt1, int paramInt2) {
    paramInt1 = 0;
    int i = paramInt2;
    int j = 0;
    try {
      while (i > 0) {
        j = paramInputStream.read(paramArrayOfbyte, paramInt1, i);
        i -= j;
        paramInt1 += j;
      } 
    } catch (Exception exception) {}
    z += paramInt2;
    return paramInt2;
  }
  
  private static int d(InputStream paramInputStream) {
    // Byte code:
    //   0: iconst_0
    //   1: istore_1
    //   2: aload_0
    //   3: invokestatic a : (Ljava/io/InputStream;)I
    //   6: istore_1
    //   7: getstatic f.e : [I
    //   10: iload_1
    //   11: aload_0
    //   12: invokestatic c : (Ljava/io/InputStream;)I
    //   15: iastore
    //   16: getstatic f.e : [I
    //   19: iload_1
    //   20: iaload
    //   21: sipush #1024
    //   24: if_icmple -> 35
    //   27: getstatic f.e : [I
    //   30: iload_1
    //   31: sipush #1024
    //   34: iastore
    //   35: getstatic f.a : [[I
    //   38: iload_1
    //   39: getstatic f.e : [I
    //   42: iload_1
    //   43: iaload
    //   44: iconst_1
    //   45: iadd
    //   46: newarray int
    //   48: aastore
    //   49: iconst_1
    //   50: istore_2
    //   51: iload_2
    //   52: getstatic f.e : [I
    //   55: iload_1
    //   56: iaload
    //   57: iconst_1
    //   58: iadd
    //   59: if_icmpge -> 79
    //   62: getstatic f.a : [[I
    //   65: iload_1
    //   66: aaload
    //   67: iload_2
    //   68: aload_0
    //   69: invokestatic c : (Ljava/io/InputStream;)I
    //   72: iastore
    //   73: iinc #2, 1
    //   76: goto -> 51
    //   79: getstatic f.b : [[B
    //   82: iload_1
    //   83: getstatic f.a : [[I
    //   86: iload_1
    //   87: aaload
    //   88: getstatic f.e : [I
    //   91: iload_1
    //   92: iaload
    //   93: iaload
    //   94: newarray byte
    //   96: aastore
    //   97: aload_0
    //   98: getstatic f.b : [[B
    //   101: iload_1
    //   102: aaload
    //   103: iconst_0
    //   104: getstatic f.b : [[B
    //   107: iload_1
    //   108: aaload
    //   109: arraylength
    //   110: invokestatic a : (Ljava/io/InputStream;[BII)I
    //   113: pop
    //   114: goto -> 118
    //   117: pop
    //   118: iload_1
    //   119: ireturn
    // Exception table:
    //   from	to	target	type
    //   2	114	117	java/lang/Exception
  }
  
  static void a(String paramString, int paramInt) {
    paramInt = paramInt;
    paramString = paramString;
    b(paramInt);
    a(paramString);
    g(paramInt);
    if (d == null) {
      d = new int[32];
      for (byte b = 0; b < 32; b++)
        d[b] = -1; 
      b = (int[][])new byte[32][];
      a = (RecordStore)new int[32][];
      e = (Graphics)new int[32];
      a = (RecordStore)new String[32][];
    } 
    if (e != null) {
      int i;
      byte[] arrayOfByte = b(i = paramInt);
      ByteArrayInputStream byteArrayInputStream = new ByteArrayInputStream(arrayOfByte);
      d[paramInt] = d(byteArrayInputStream);
    } else {
      d[paramInt] = d((InputStream)a);
    } 
    f();
    i(d[paramInt]);
  }
  
  static void b(String paramString, int paramInt) {
    paramInt = paramInt;
    paramString = paramString;
    if (d == null || b == null)
      return; 
    a(paramString);
    g(paramInt);
    if (e != null) {
      int i;
      byte[] arrayOfByte = b(i = paramInt);
      ByteArrayInputStream byteArrayInputStream = new ByteArrayInputStream(arrayOfByte);
      d[paramInt] = d(byteArrayInputStream);
    } else {
      d[paramInt] = d((InputStream)a);
    } 
    f();
    i(d[paramInt]);
  }
  
  private static String a(byte[] paramArrayOfbyte, int paramInt1, int paramInt2) {
    char[] arrayOfChar = new char[paramInt2];
    byte b = 0;
    int i = paramInt1;
    paramInt1 += paramInt2;
    while (i < paramInt1) {
      if ((paramArrayOfbyte[i] & 0x80) == 0) {
        arrayOfChar[b++] = (char)paramArrayOfbyte[i++];
        continue;
      } 
      if ((paramArrayOfbyte[i] & 0xE0) == 224 && i + 2 < paramInt1 && (paramArrayOfbyte[i + 1] & 0xC0) == 128 && (paramArrayOfbyte[i + 2] & 0xC0) == 128) {
        arrayOfChar[b++] = (char)((paramArrayOfbyte[i] & 0xF) << 12 | (paramArrayOfbyte[i + 1] & 0x3F) << 6 | paramArrayOfbyte[i + 2] & 0x3F);
        i += 3;
        continue;
      } 
      if ((paramArrayOfbyte[i] & 0xC0) == 192 && i + 1 < paramInt1 && (paramArrayOfbyte[i + 1] & 0xC0) == 128) {
        arrayOfChar[b++] = (char)((paramArrayOfbyte[i] & 0x1F) << 6 | paramArrayOfbyte[i + 1] & 0x3F);
        i += 2;
        continue;
      } 
      return "";
    } 
    return new String(arrayOfChar, 0, b);
  }
  
  static String b(int paramInt) {
    int i = paramInt >> 10;
    paramInt &= 0x3FF;
    if (a != null && a[i] != null)
      return (String)a[i][paramInt]; 
    try {
      int j;
      return ((j = a[i][paramInt + 1] - a[i][paramInt]) == 0) ? null : (!b.equals("UTF-8") ? new String((byte[])b[i], a[i][paramInt], j, (String)b) : a((byte[])b[i], a[i][paramInt], j));
    } catch (Exception exception) {
      return null;
    } 
  }
  
  static final int c(int paramInt) {
    return (e == null || d == null) ? 0 : e[d[19]];
  }
  
  private static void i(int paramInt) {
    if (e[paramInt] == null)
      return; 
    String[] arrayOfString = new String[e[paramInt]];
    for (byte b = 0; b < e[paramInt]; b++)
      arrayOfString[b] = b(b + (paramInt << 10)); 
    a[paramInt] = (RecordStore)arrayOfString;
    a[paramInt] = null;
    b[paramInt] = null;
  }
  
  static void b(int paramInt) {
    // Byte code:
    //   0: getstatic f.d : [I
    //   3: ifnull -> 81
    //   6: getstatic f.d : [I
    //   9: iload_0
    //   10: iaload
    //   11: dup
    //   12: istore_1
    //   13: iconst_m1
    //   14: if_icmpne -> 18
    //   17: return
    //   18: getstatic f.a : [[Ljava/lang/String;
    //   21: iload_1
    //   22: aaload
    //   23: ifnull -> 57
    //   26: iconst_0
    //   27: istore_2
    //   28: iload_2
    //   29: getstatic f.e : [I
    //   32: iload_1
    //   33: iaload
    //   34: if_icmpge -> 51
    //   37: getstatic f.a : [[Ljava/lang/String;
    //   40: iload_1
    //   41: aaload
    //   42: iload_2
    //   43: aconst_null
    //   44: aastore
    //   45: iinc #2, 1
    //   48: goto -> 28
    //   51: getstatic f.a : [[Ljava/lang/String;
    //   54: iload_1
    //   55: aconst_null
    //   56: aastore
    //   57: getstatic f.a : [[I
    //   60: iload_1
    //   61: aconst_null
    //   62: aastore
    //   63: getstatic f.b : [[B
    //   66: iload_1
    //   67: aconst_null
    //   68: aastore
    //   69: getstatic f.e : [I
    //   72: iload_1
    //   73: iconst_0
    //   74: iastore
    //   75: getstatic f.d : [I
    //   78: iload_0
    //   79: iconst_m1
    //   80: iastore
    //   81: return
  }
  
  static String a(int paramInt1, int paramInt2) {
    String str2 = " ";
    paramInt2 = paramInt2;
    if ((paramInt1 = paramInt1) < 1000)
      return "" + paramInt1; 
    String str3 = "";
    switch (paramInt2) {
      case 0:
      case 7:
      case 8:
      case 9:
        str3 = ",";
        break;
      case 1:
      case 5:
        str3 = ".";
        break;
      case 3:
      case 12:
      case 13:
        str3 = str2;
        break;
      case 2:
      case 4:
      case 6:
      case 10:
        if (paramInt1 >= 10000)
          str3 = str2; 
        break;
      case 11:
      case 14:
        if (paramInt1 >= 10000)
          str3 = "."; 
        break;
      default:
        return "" + paramInt1;
    } 
    String str1 = "";
    int i = (paramInt1 % 1000 < 0) ? -(paramInt1 % 1000) : (paramInt1 % 1000);
    paramInt1 /= 1000;
    while (true) {
      if (i != 0 || paramInt1 != 0) {
        if (i < 10) {
          str1 = "00" + ((i < 0) ? -i : i) + str1;
        } else if (i < 100) {
          str1 = "0" + ((i < 0) ? -i : i) + str1;
        } else {
          str1 = ((i < 0) ? -i : i) + str1;
        } 
        i = paramInt1 % 1000;
        if ((paramInt1 /= 1000) != 0) {
          str1 = str3 + str1;
          continue;
        } 
        if (i != 0) {
          str1 = i + str3 + str1;
          i = 0;
        } 
        continue;
      } 
      return str1;
    } 
  }
  
  public static boolean a(int paramInt) {
    return (d == null) ? false : ((d[18] >= 0));
  }
  
  private static void m() {
    if (a == null)
      return; 
    try {
      a.closeRecordStore();
    } catch (RecordStoreException recordStoreException) {}
    a = null;
  }
  
  private static void c(String paramString) {
    a = RecordStore.openRecordStore(paramString, true);
  }
  
  static byte[] a(String paramString) {
    return b(paramString);
  }
  
  private static byte[] b(String paramString) {
    byte[] arrayOfByte = null;
    try {
      c(paramString);
      if (a.getNumRecords() > 0)
        arrayOfByte = a.getRecord(1); 
    } catch (RecordStoreException recordStoreException) {
      arrayOfByte = null;
    } 
    m();
    return arrayOfByte;
  }
  
  static void a(String paramString, byte[] paramArrayOfbyte) {
    int i = paramArrayOfbyte.length;
    boolean bool = false;
    paramArrayOfbyte = paramArrayOfbyte;
    String str = paramString;
    try {
      c(str);
      if (a.getNumRecords() > 0) {
        a.setRecord(1, paramArrayOfbyte, 0, i);
      } else {
        a.addRecord(paramArrayOfbyte, 0, i);
      } 
    } catch (RecordStoreException recordStoreException) {}
    m();
  }
  
  public static void c(int paramInt) {
    // Byte code:
    //   0: iload_0
    //   1: getstatic f.A : I
    //   4: if_icmpne -> 13
    //   7: getstatic f.b : Ljavax/microedition/lcdui/Image;
    //   10: ifnonnull -> 69
    //   13: iload_0
    //   14: putstatic f.A : I
    //   17: getstatic d.a : [I
    //   20: dup
    //   21: putstatic f.f : [I
    //   24: ifnonnull -> 35
    //   27: sipush #1024
    //   30: newarray int
    //   32: putstatic f.f : [I
    //   35: sipush #1024
    //   38: istore_1
    //   39: iload_1
    //   40: ifle -> 55
    //   43: getstatic f.f : [I
    //   46: iinc #1, -1
    //   49: iload_1
    //   50: iload_0
    //   51: iastore
    //   52: goto -> 39
    //   55: getstatic f.f : [I
    //   58: bipush #32
    //   60: bipush #32
    //   62: iconst_1
    //   63: invokestatic a : ([IIIZ)Ljavax/microedition/lcdui/Image;
    //   66: putstatic f.b : Ljavax/microedition/lcdui/Image;
    //   69: return
  }
  
  public static void f(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    Graphics graphics;
    int i = (graphics = paramGraphics).getClipX();
    int j = (graphics = paramGraphics).getClipY();
    int k = (graphics = paramGraphics).getClipWidth();
    int m = (graphics = paramGraphics).getClipHeight();
    int n = (paramInt1 > i) ? paramInt1 : i;
    int i1 = (paramInt2 > j) ? paramInt2 : j;
    paramInt3 = ((paramInt1 + paramInt3 < i + k) ? (paramInt1 + paramInt3) : (i + k)) - n;
    paramInt4 = ((paramInt2 + paramInt4 < j + m) ? (paramInt2 + paramInt4) : (j + m)) - i1;
    if (paramInt3 <= 0 || paramInt4 <= 0)
      return; 
    b(paramGraphics, n, i1, paramInt3, paramInt4);
    paramInt3 += n;
    paramInt4 += i1;
    for (paramInt1 = n; paramInt1 < paramInt3; paramInt1 += 32) {
      for (paramInt2 = i1; paramInt2 < paramInt4; paramInt2 += 32)
        a(paramGraphics, (Image)b, paramInt1, paramInt2, 20); 
    } 
    b(paramGraphics, i, j, k, m);
  }
  
  static final void h() {
    B = 0;
    I = 0;
    E = 0;
    F = 0;
    G = f;
    H = g;
    b = new int[13][];
    C = 0;
    g = true;
  }
  
  static final Image a() {
    return c;
  }
  
  static final void d(int paramInt) {
    paramInt = 0;
    paramInt = paramInt;
    B |= 1 << paramInt;
    if ((1 << paramInt & 0x27F) != 0)
      B &= 0xFFFFFD80; 
    if ((1 << paramInt & 0x1F) != 0) {
      paramInt = paramInt;
      C |= 1 << paramInt;
    } 
  }
  
  static final void e(int paramInt) {
    paramInt = 0;
    paramInt = paramInt;
    B &= 1 << paramInt ^ 0xFFFFFFFF;
    if ((1 << paramInt & 0x1F) != 0) {
      paramInt = paramInt;
      C &= 1 << paramInt ^ 0xFFFFFFFF;
    } 
  }
  
  static final void i() {
    B &= 0xFFFFE21F;
  }
  
  static final void f(int paramInt) {
    I += paramInt;
  }
  
  static final void a(Graphics paramGraphics, int paramInt) {}
  
  static final void b(Graphics paramGraphics, int paramInt) {}
  
  public static void a(int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6, int paramInt7) {
    int i = paramInt5 >> 16 & 0xFF;
    int j = paramInt5 >> 8 & 0xFF;
    paramInt5 &= 0xFF;
    int k = paramInt6 >> 16 & 0xFF;
    int m = paramInt6 >> 8 & 0xFF;
    paramInt6 &= 0xFF;
    k -= i;
    m -= j;
    paramInt6 -= paramInt5;
    paramInt3 = paramInt1 + paramInt3 - 1;
    paramInt4 = paramInt2 + paramInt4 - 1;
    i <<= 16;
    j <<= 16;
    paramInt5 <<= 16;
    if (paramInt7 == 4) {
      paramInt7 = paramInt3 - paramInt1;
      k = (k << 16) / paramInt7;
      m = (m << 16) / paramInt7;
      paramInt6 = (paramInt6 << 16) / paramInt7;
      for (paramInt7 = paramInt3; paramInt7 >= paramInt1; paramInt7--) {
        a(i >> 16, j >> 16, paramInt5 >> 16);
        c(paramInt7, paramInt2, paramInt7, paramInt4);
        i += k;
        j += m;
        paramInt5 += paramInt6;
      } 
    } else if (paramInt7 == 8) {
      paramInt7 = paramInt3 - paramInt1;
      k = (k << 16) / paramInt7;
      m = (m << 16) / paramInt7;
      paramInt6 = (paramInt6 << 16) / paramInt7;
      for (paramInt7 = paramInt1; paramInt7 <= paramInt3; paramInt7++) {
        a(i >> 16, j >> 16, paramInt5 >> 16);
        c(paramInt7, paramInt2, paramInt7, paramInt4);
        i += k;
        j += m;
        paramInt5 += paramInt6;
      } 
    } else if (paramInt7 == 16) {
      paramInt7 = paramInt4 - paramInt2;
      k = (k << 16) / paramInt7;
      m = (m << 16) / paramInt7;
      paramInt6 = (paramInt6 << 16) / paramInt7;
      for (paramInt7 = paramInt4; paramInt7 >= paramInt2; paramInt7--) {
        a(i >> 16, j >> 16, paramInt5 >> 16);
        c(paramInt1, paramInt7, paramInt3, paramInt7);
        i += k;
        j += m;
        paramInt5 += paramInt6;
      } 
    } else if (paramInt7 == 32) {
      paramInt7 = paramInt4 - paramInt2;
      k = (k << 16) / paramInt7;
      m = (m << 16) / paramInt7;
      paramInt6 = (paramInt6 << 16) / paramInt7;
      for (paramInt7 = paramInt2; paramInt7 <= paramInt4; paramInt7++) {
        a(i >> 16, j >> 16, paramInt5 >> 16);
        c(paramInt1, paramInt7, paramInt3, paramInt7);
        i += k;
        j += m;
        paramInt5 += paramInt6;
      } 
    } 
  }
}


/* Location:              /home/takurukagami/Downloads/ZombieInfection2_LG_GT500_EN_IGP_ATT_MRC_TS_128_GT505.jar!/f.class
 * Java compiler version: 1 (45.3)
 * JD-Core Version:       1.1.3
 */