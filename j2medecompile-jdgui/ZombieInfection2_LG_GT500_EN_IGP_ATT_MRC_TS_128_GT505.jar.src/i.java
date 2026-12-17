import java.io.InputStream;
import java.util.Hashtable;
import javax.microedition.lcdui.Canvas;
import javax.microedition.lcdui.Command;
import javax.microedition.lcdui.CommandListener;
import javax.microedition.lcdui.Displayable;
import javax.microedition.lcdui.Font;
import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.Image;
import javax.microedition.midlet.MIDlet;
import javax.microedition.rms.RecordStore;

public final class i implements Runnable, CommandListener {
  private static String a = "2.1";
  
  private static String b = "IGP-Signature=" + a;
  
  private static String c = "";
  
  private static int a = false;
  
  private static String d;
  
  private static Font a;
  
  private static int b = 13568256;
  
  private static int c = 2;
  
  private static int d = 2;
  
  private static int e;
  
  private static int f;
  
  private static int g;
  
  private static int h = Character.MIN_VALUE;
  
  private static boolean[] a = new boolean[1];
  
  private static int[] a = new int[1];
  
  private static int i;
  
  private static int j = -1;
  
  private static int k = true;
  
  private static int l;
  
  private static int m;
  
  private static int n;
  
  private static int o;
  
  private static int p;
  
  private static int q;
  
  private static int r;
  
  private static int s;
  
  private static int t;
  
  private static int u;
  
  private static int v;
  
  private static int w;
  
  private static int x;
  
  private static int y;
  
  private static int z;
  
  private static int A;
  
  private static int B;
  
  private static int C;
  
  private static int D;
  
  private static int E;
  
  private static int F;
  
  private static int G;
  
  private static int H;
  
  private static int I;
  
  private static int J = 14;
  
  private static int K;
  
  private static int[] b;
  
  private static byte[][] a;
  
  private static int L;
  
  private static byte[] a;
  
  private static int M;
  
  private static int N = 0;
  
  private static int O = 1;
  
  private static int P = 2;
  
  private static int Q = 3;
  
  private static Image[] a;
  
  private static int R;
  
  private static int[] c;
  
  private static int S;
  
  private static int T;
  
  private static boolean a;
  
  private static final String[] a = new String[] { "URL-WN", "URL-BS", "URL" };
  
  private static String e;
  
  private static boolean b;
  
  private static boolean c;
  
  private static String[] b = new String[0];
  
  private static String[] c;
  
  private static String[] d;
  
  private static String[] e;
  
  private static int U;
  
  private static int V;
  
  private static String[] f;
  
  private static short[] a;
  
  private static int W;
  
  private static boolean d;
  
  private static boolean e;
  
  private static MIDlet a;
  
  private static Canvas a;
  
  private static String f;
  
  private static boolean f = false;
  
  private static CommandListener a = null;
  
  private static i a = null;
  
  private static boolean g = false;
  
  private static String g = null;
  
  private static boolean h = Character.MIN_VALUE;
  
  private static boolean i = Character.MIN_VALUE;
  
  private static int X;
  
  private static int Y;
  
  private static int Z;
  
  private static int aa;
  
  private static int ab;
  
  private static int ac;
  
  private static Image[] b;
  
  private static Image[] c;
  
  private static Image a;
  
  private static Image b;
  
  private static Image c;
  
  private static Image d;
  
  private static Image e;
  
  private static Image f;
  
  private static Image g;
  
  private static Image h;
  
  private static Image i;
  
  private static Image j;
  
  private static Image k;
  
  private static Image l;
  
  private static Image m;
  
  private static Image n;
  
  private static Image[] d;
  
  private static Image o;
  
  private static Image p;
  
  private static Image[][] a;
  
  private static String[][] a;
  
  private static int[][] a;
  
  private static int[][] b;
  
  private static int[] d;
  
  private static int ad;
  
  private static int ae;
  
  private static int af;
  
  private static int ag;
  
  private static int ah;
  
  private static int ai;
  
  private static int aj;
  
  private static int ak;
  
  private static int al;
  
  private static int am;
  
  private static int an = -1;
  
  private static String[] g;
  
  private static int[] e;
  
  private static boolean[] b;
  
  private static int ao = 0;
  
  private static int ap;
  
  private static boolean j;
  
  private static byte a;
  
  private static byte b;
  
  private static boolean k;
  
  private static int aq;
  
  private static int ar;
  
  private static int as;
  
  private static int at;
  
  private static int au;
  
  private static int av;
  
  private static String h;
  
  private static String i;
  
  private static String j = "";
  
  private static int aw;
  
  private static int ax;
  
  private static int ay;
  
  private static int az;
  
  private static Command a;
  
  private static Command b;
  
  private static int aA = 0;
  
  private static boolean l = false;
  
  private static boolean m = false;
  
  private static int aB = -1;
  
  private static int aC = -1;
  
  private static int aD = -1;
  
  private static int aE = -1;
  
  private static int aF;
  
  private static int aG;
  
  private static int aH;
  
  private static Hashtable a = new Hashtable();
  
  private static boolean n = false;
  
  private static int aI = 0;
  
  private static short[] b = new short[50];
  
  private static boolean b() {
    a();
    try {
      InputStream inputStream = null;
      b = (short[])new int[K = (K = (inputStream = a("/dataIGP")).read() & 0xFF) + ((inputStream.read() & 0xFF) << 8)];
      for (byte b = 0; b < K; b++) {
        b[b] = inputStream.read() & 0xFF;
        b[b] = b[b] + ((inputStream.read() & 0xFF) << 8);
        b[b] = b[b] + ((inputStream.read() & 0xFF) << 16);
        b[b] = b[b] + ((inputStream.read() & 0xFF) << 24);
      } 
      inputStream.close();
    } catch (Exception exception) {
      return false;
    } 
    return true;
  }
  
  private static void a() {
    b = null;
    a = null;
    K = 0;
    System.gc();
  }
  
  private static byte[] a(int paramInt) {
    if (paramInt < 0 || paramInt >= K - 1)
      return null; 
    int j;
    if ((j = b[paramInt + 1] - b[paramInt]) == 0)
      return null; 
    byte[] arrayOfByte = null;
    try {
      InputStream inputStream = null;
      (inputStream = a("/dataIGP")).skip((2 + 4 * K + b[paramInt]));
      for (paramInt = (arrayOfByte = new byte[j]).length; paramInt > 0; paramInt -= inputStream.read(arrayOfByte));
      inputStream.close();
    } catch (Exception exception) {}
    return arrayOfByte;
  }
  
  private static int a(byte[] paramArrayOfbyte) {
    return (paramArrayOfbyte[L++] & 0xFF) + ((paramArrayOfbyte[L++] & 0xFF) << 8);
  }
  
  private static byte[] a(byte[] paramArrayOfbyte) {
    int j;
    byte[] arrayOfByte = new byte[j = a(paramArrayOfbyte)];
    System.arraycopy(paramArrayOfbyte, L, arrayOfByte, 0, j);
    L += j;
    return arrayOfByte;
  }
  
  private static Image a(byte[] paramArrayOfbyte) {
    return Image.createImage(paramArrayOfbyte = a(paramArrayOfbyte), 0, paramArrayOfbyte.length);
  }
  
  private static String a(int paramInt) {
    return "" + f[paramInt];
  }
  
  private static int a(int paramInt1, int paramInt2) {
    // Byte code:
    //   0: getstatic i.aI : I
    //   3: ifeq -> 89
    //   6: iload_1
    //   7: ifeq -> 17
    //   10: iload_1
    //   11: getstatic i.O : I
    //   14: if_icmpne -> 72
    //   17: getstatic i.a : [B
    //   20: iload_0
    //   21: bipush #6
    //   23: imul
    //   24: iload_1
    //   25: iadd
    //   26: baload
    //   27: sipush #255
    //   30: iand
    //   31: istore_2
    //   32: getstatic i.a : [B
    //   35: iload_0
    //   36: bipush #6
    //   38: imul
    //   39: iload_1
    //   40: iadd
    //   41: iconst_1
    //   42: iadd
    //   43: baload
    //   44: sipush #255
    //   47: iand
    //   48: istore_0
    //   49: iconst_0
    //   50: istore_1
    //   51: iconst_0
    //   52: iload_0
    //   53: sipush #255
    //   56: iand
    //   57: bipush #8
    //   59: ishl
    //   60: ior
    //   61: dup
    //   62: istore_1
    //   63: iload_2
    //   64: sipush #255
    //   67: iand
    //   68: ior
    //   69: dup
    //   70: istore_1
    //   71: ireturn
    //   72: getstatic i.a : [B
    //   75: iload_0
    //   76: bipush #6
    //   78: imul
    //   79: iload_1
    //   80: iadd
    //   81: baload
    //   82: sipush #255
    //   85: iand
    //   86: dup
    //   87: istore_2
    //   88: ireturn
    //   89: getstatic i.a : [B
    //   92: iload_0
    //   93: iconst_2
    //   94: ishl
    //   95: iload_1
    //   96: iadd
    //   97: baload
    //   98: sipush #255
    //   101: iand
    //   102: ireturn
  }
  
  private static void a(int paramInt1, Graphics paramGraphics, int paramInt2, int paramInt3, int paramInt4) {
    a(a(paramInt1), paramGraphics, aw, paramInt2, paramInt3, paramInt4);
  }
  
  private static void a(String paramString, Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    a(paramString, paramGraphics, paramInt2, paramInt3, paramInt4);
  }
  
  private static void a(String paramString, Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3) {
    // Byte code:
    //   0: aload_0
    //   1: astore_0
    //   2: aconst_null
    //   3: astore #5
    //   5: aload_0
    //   6: invokevirtual toCharArray : ()[C
    //   9: astore #5
    //   11: getstatic i.c : [I
    //   14: iconst_0
    //   15: iconst_0
    //   16: iastore
    //   17: iconst_0
    //   18: putstatic i.T : I
    //   21: iconst_0
    //   22: istore #6
    //   24: iconst_0
    //   25: istore #8
    //   27: iconst_0
    //   28: istore #9
    //   30: aload_0
    //   31: invokevirtual length : ()I
    //   34: istore #10
    //   36: iconst_0
    //   37: istore #11
    //   39: getstatic i.aw : I
    //   42: sipush #176
    //   45: if_icmpgt -> 62
    //   48: getstatic i.e : [I
    //   51: getstatic i.Z : I
    //   54: iaload
    //   55: iconst_4
    //   56: if_icmpne -> 62
    //   59: iinc #11, 2
    //   62: iconst_0
    //   63: istore #7
    //   65: iload #7
    //   67: iload #10
    //   69: if_icmpge -> 298
    //   72: aload #5
    //   74: iload #7
    //   76: caload
    //   77: istore_0
    //   78: iload #6
    //   80: bipush #10
    //   82: if_icmpge -> 89
    //   85: iconst_1
    //   86: goto -> 90
    //   89: iconst_0
    //   90: istore #12
    //   92: iload_0
    //   93: bipush #10
    //   95: if_icmpne -> 102
    //   98: iconst_1
    //   99: goto -> 103
    //   102: iconst_0
    //   103: istore #13
    //   105: iload_0
    //   106: bipush #92
    //   108: if_icmpne -> 115
    //   111: iconst_1
    //   112: goto -> 116
    //   115: iconst_0
    //   116: istore #14
    //   118: iload #7
    //   120: iload #10
    //   122: iconst_1
    //   123: isub
    //   124: if_icmpeq -> 143
    //   127: aload #5
    //   129: iload #7
    //   131: iconst_1
    //   132: iadd
    //   133: caload
    //   134: bipush #78
    //   136: if_icmpne -> 143
    //   139: iconst_1
    //   140: goto -> 144
    //   143: iconst_0
    //   144: istore #15
    //   146: iload #7
    //   148: iload #10
    //   150: iconst_1
    //   151: isub
    //   152: if_icmpeq -> 171
    //   155: aload #5
    //   157: iload #7
    //   159: iconst_1
    //   160: iadd
    //   161: caload
    //   162: bipush #110
    //   164: if_icmpne -> 171
    //   167: iconst_1
    //   168: goto -> 172
    //   171: iconst_0
    //   172: istore #16
    //   174: iload #12
    //   176: ifeq -> 263
    //   179: iload #13
    //   181: ifne -> 199
    //   184: iload #14
    //   186: ifeq -> 263
    //   189: iload #15
    //   191: ifne -> 199
    //   194: iload #16
    //   196: ifeq -> 263
    //   199: iload #14
    //   201: ifeq -> 217
    //   204: iload #15
    //   206: ifne -> 214
    //   209: iload #16
    //   211: ifeq -> 217
    //   214: iinc #7, 1
    //   217: getstatic i.c : [I
    //   220: iload #6
    //   222: dup2
    //   223: iaload
    //   224: getstatic i.h : I
    //   227: isub
    //   228: iastore
    //   229: getstatic i.c : [I
    //   232: iload #6
    //   234: iaload
    //   235: getstatic i.T : I
    //   238: if_icmple -> 250
    //   241: getstatic i.c : [I
    //   244: iload #6
    //   246: iaload
    //   247: putstatic i.T : I
    //   250: getstatic i.c : [I
    //   253: iinc #6, 1
    //   256: iload #6
    //   258: iconst_0
    //   259: iastore
    //   260: goto -> 292
    //   263: iload_0
    //   264: ifeq -> 292
    //   267: iload_0
    //   268: iconst_1
    //   269: if_icmpeq -> 292
    //   272: getstatic i.c : [I
    //   275: iload #6
    //   277: dup2
    //   278: iaload
    //   279: iload_0
    //   280: getstatic i.P : I
    //   283: invokestatic a : (II)I
    //   286: getstatic i.h : I
    //   289: iadd
    //   290: iadd
    //   291: iastore
    //   292: iinc #7, 1
    //   295: goto -> 65
    //   298: getstatic i.c : [I
    //   301: iload #6
    //   303: dup2
    //   304: iaload
    //   305: getstatic i.h : I
    //   308: isub
    //   309: iastore
    //   310: getstatic i.c : [I
    //   313: iload #6
    //   315: iaload
    //   316: getstatic i.T : I
    //   319: if_icmple -> 331
    //   322: getstatic i.c : [I
    //   325: iload #6
    //   327: iaload
    //   328: putstatic i.T : I
    //   331: iload #6
    //   333: iconst_1
    //   334: iadd
    //   335: getstatic i.M : I
    //   338: imul
    //   339: iload #6
    //   341: iload #11
    //   343: iconst_0
    //   344: iadd
    //   345: imul
    //   346: iadd
    //   347: putstatic i.S : I
    //   350: getstatic i.a : Z
    //   353: ifne -> 856
    //   356: iload_3
    //   357: iload #11
    //   359: iconst_0
    //   360: iadd
    //   361: iload #6
    //   363: imul
    //   364: iconst_2
    //   365: idiv
    //   366: iadd
    //   367: istore_3
    //   368: iconst_0
    //   369: istore #6
    //   371: iload #4
    //   373: bipush #32
    //   375: iand
    //   376: ifeq -> 388
    //   379: iload_3
    //   380: getstatic i.S : I
    //   383: isub
    //   384: istore_3
    //   385: goto -> 403
    //   388: iload #4
    //   390: iconst_2
    //   391: iand
    //   392: ifeq -> 403
    //   395: iload_3
    //   396: getstatic i.S : I
    //   399: iconst_1
    //   400: ishr
    //   401: isub
    //   402: istore_3
    //   403: iload_2
    //   404: istore #12
    //   406: iconst_1
    //   407: istore #8
    //   409: iconst_0
    //   410: istore #9
    //   412: aload_1
    //   413: iconst_0
    //   414: iconst_0
    //   415: getstatic i.aw : I
    //   418: getstatic i.ax : I
    //   421: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   424: iconst_0
    //   425: istore #7
    //   427: iload #7
    //   429: iload #10
    //   431: if_icmpge -> 839
    //   434: aload #5
    //   436: iload #7
    //   438: caload
    //   439: istore_0
    //   440: iload #8
    //   442: ifeq -> 491
    //   445: iload_2
    //   446: istore #12
    //   448: iload #4
    //   450: bipush #8
    //   452: iand
    //   453: ifeq -> 469
    //   456: iload_2
    //   457: getstatic i.c : [I
    //   460: iload #6
    //   462: iaload
    //   463: isub
    //   464: istore #12
    //   466: goto -> 488
    //   469: iload #4
    //   471: iconst_1
    //   472: iand
    //   473: ifeq -> 488
    //   476: iload_2
    //   477: getstatic i.c : [I
    //   480: iload #6
    //   482: iaload
    //   483: iconst_1
    //   484: ishr
    //   485: isub
    //   486: istore #12
    //   488: iconst_0
    //   489: istore #8
    //   491: iload #6
    //   493: bipush #10
    //   495: if_icmpge -> 502
    //   498: iconst_1
    //   499: goto -> 503
    //   502: iconst_0
    //   503: istore #13
    //   505: iload_0
    //   506: bipush #10
    //   508: if_icmpne -> 515
    //   511: iconst_1
    //   512: goto -> 516
    //   515: iconst_0
    //   516: istore #14
    //   518: iload_0
    //   519: bipush #92
    //   521: if_icmpne -> 528
    //   524: iconst_1
    //   525: goto -> 529
    //   528: iconst_0
    //   529: istore #15
    //   531: iload #7
    //   533: iload #10
    //   535: iconst_1
    //   536: isub
    //   537: if_icmpeq -> 556
    //   540: aload #5
    //   542: iload #7
    //   544: iconst_1
    //   545: iadd
    //   546: caload
    //   547: bipush #78
    //   549: if_icmpne -> 556
    //   552: iconst_1
    //   553: goto -> 557
    //   556: iconst_0
    //   557: istore #16
    //   559: iload #7
    //   561: iload #10
    //   563: iconst_1
    //   564: isub
    //   565: if_icmpeq -> 584
    //   568: aload #5
    //   570: iload #7
    //   572: iconst_1
    //   573: iadd
    //   574: caload
    //   575: bipush #110
    //   577: if_icmpne -> 584
    //   580: iconst_1
    //   581: goto -> 585
    //   584: iconst_0
    //   585: istore #17
    //   587: iload #13
    //   589: ifeq -> 653
    //   592: iload #14
    //   594: ifne -> 612
    //   597: iload #15
    //   599: ifeq -> 653
    //   602: iload #16
    //   604: ifne -> 612
    //   607: iload #17
    //   609: ifeq -> 653
    //   612: iload #15
    //   614: ifeq -> 630
    //   617: iload #16
    //   619: ifne -> 627
    //   622: iload #17
    //   624: ifeq -> 630
    //   627: iinc #7, 1
    //   630: iload_3
    //   631: getstatic i.M : I
    //   634: iload #11
    //   636: iadd
    //   637: iconst_1
    //   638: isub
    //   639: iadd
    //   640: istore_3
    //   641: iinc #6, 1
    //   644: iconst_1
    //   645: istore #8
    //   647: iconst_1
    //   648: istore #9
    //   650: goto -> 833
    //   653: iload #9
    //   655: ifeq -> 722
    //   658: iconst_0
    //   659: istore #9
    //   661: aload #5
    //   663: iload #7
    //   665: iconst_2
    //   666: isub
    //   667: caload
    //   668: dup
    //   669: istore #13
    //   671: bipush #32
    //   673: if_icmpne -> 695
    //   676: iload #12
    //   678: iload #13
    //   680: getstatic i.P : I
    //   683: invokestatic a : (II)I
    //   686: getstatic i.h : I
    //   689: iadd
    //   690: iconst_1
    //   691: ishr
    //   692: isub
    //   693: istore #12
    //   695: iload_0
    //   696: bipush #32
    //   698: if_icmpne -> 722
    //   701: iload #12
    //   703: iload_0
    //   704: getstatic i.P : I
    //   707: invokestatic a : (II)I
    //   710: getstatic i.h : I
    //   713: iadd
    //   714: iconst_1
    //   715: ishr
    //   716: iadd
    //   717: istore #12
    //   719: goto -> 833
    //   722: aload_1
    //   723: iload #12
    //   725: iload_3
    //   726: iload_0
    //   727: getstatic i.P : I
    //   730: invokestatic a : (II)I
    //   733: iload_0
    //   734: getstatic i.Q : I
    //   737: invokestatic a : (II)I
    //   740: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   743: aload_1
    //   744: getstatic i.a : [Ljavax/microedition/lcdui/Image;
    //   747: getstatic i.R : I
    //   750: aaload
    //   751: iload_0
    //   752: iconst_0
    //   753: invokestatic a : (II)I
    //   756: iload_0
    //   757: getstatic i.O : I
    //   760: invokestatic a : (II)I
    //   763: iload_0
    //   764: getstatic i.P : I
    //   767: invokestatic a : (II)I
    //   770: iload_0
    //   771: getstatic i.Q : I
    //   774: invokestatic a : (II)I
    //   777: iload #12
    //   779: iload_3
    //   780: istore #20
    //   782: istore #19
    //   784: istore #18
    //   786: istore #17
    //   788: istore #16
    //   790: istore #15
    //   792: astore #14
    //   794: dup
    //   795: astore #13
    //   797: aload #14
    //   799: iload #15
    //   801: iload #16
    //   803: iload #17
    //   805: iload #18
    //   807: iconst_0
    //   808: iload #19
    //   810: iload #20
    //   812: bipush #20
    //   814: invokevirtual drawRegion : (Ljavax/microedition/lcdui/Image;IIIIIIII)V
    //   817: iload #12
    //   819: iload_0
    //   820: getstatic i.P : I
    //   823: invokestatic a : (II)I
    //   826: getstatic i.h : I
    //   829: iadd
    //   830: iadd
    //   831: istore #12
    //   833: iinc #7, 1
    //   836: goto -> 427
    //   839: aload_1
    //   840: iconst_0
    //   841: iconst_0
    //   842: getstatic i.aw : I
    //   845: getstatic i.ax : I
    //   848: invokestatic b : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   851: iconst_1
    //   852: putstatic i.R : I
    //   855: return
    //   856: iconst_0
    //   857: putstatic i.a : Z
    //   860: return
  }
  
  public static void a(MIDlet paramMIDlet, Canvas paramCanvas, int paramInt1, int paramInt2) {
    paramMIDlet = null;
    paramInt2 = 240;
    paramInt1 = 400;
    paramCanvas = paramCanvas;
    paramMIDlet = paramMIDlet;
    (new StringBuffer()).append("initialize(midlet = ").append(paramMIDlet).append(", game = ").append(paramCanvas).append(", screenWidth = ").append(paramInt1).append(", screenHeight = ").append(paramInt2).append(", cmdListener = ").append((Object)null).append(")");
    aw = paramInt1;
    ax = paramInt2;
    ay = aw >> 1;
    az = ax >> 1;
    e = ax * 5 / 100;
    f = ax / 2;
    g = ax * 93 / 100;
    if (2 > aw)
      c = 2; 
    if (2 > aw)
      d = 2; 
    if (a == null && paramCanvas != null) {
      a = (Hashtable)paramMIDlet;
      a = (Hashtable)paramCanvas;
      b();
      short[] arrayOfShort = b;
      (new StringBuffer()).append((String)arrayOfShort).append("");
    } 
  }
  
  private static boolean a(String paramString, int paramInt) {
    if (paramString == null)
      return ((paramInt & 0x1) == 0); 
    paramString = paramString.trim();
    return (((paramInt & 0x1) == 0 || paramString.length() != 0) && ((paramInt & 0x2) == 0 || paramString.toUpperCase().compareTo("DEL") != 0) && ((paramInt & 0x4) == 0 || (paramString.toUpperCase().compareTo("NO") != 0 && paramString.toUpperCase().compareTo("0") != 0)));
  }
  
  private static String a(String paramString1, String paramString2, String paramString3) {
    String str = "";
    try {
      if (paramString3 != null && paramString1 != null && paramString2 != null) {
        int j = paramString1.indexOf(paramString2 + "=");
        paramString3 = paramString3.trim();
        if (j >= 0 && paramString3.length() > 0) {
          j += paramString2.length() + 1;
          int k;
          if ((k = paramString1.indexOf(";", j)) < 0)
            k = paramString1.length(); 
          String str1;
          if ((str1 = (str1 = paramString1.substring(j, k)).trim()).length() == 0 || str1.compareTo("0") == 0 || str1.toUpperCase().compareTo("NO") == 0) {
            str1 = "";
          } else if (str1.toUpperCase().compareTo("DEL") != 0 && paramString2.compareTo("OP") != 0) {
            int m;
            if ((m = paramString3.indexOf("XXXX")) >= 0) {
              str1 = paramString3.substring(0, m) + str1 + paramString3.substring(m + "XXXX".length());
            } else {
              str1 = paramString3;
            } 
          } 
        } 
      } 
    } catch (Exception exception) {
      str = "";
    } 
    return str;
  }
  
  private static void a(int paramInt1, String paramString1, int paramInt2, String paramString2, String paramString3) {
    try {
      String str = null;
      if (c != null) {
        str = paramString2;
        str = a(a.getAppProperty(str), paramString1, paramString3);
      } else {
        str = "URL-" + paramString1;
        str = a.getAppProperty(str);
      } 
      boolean bool;
      if ((bool = a(str, 7)) && (str.toUpperCase().compareTo("NO") != 0 || str.toUpperCase().compareTo("0") != 0)) {
        b[paramInt1] = 1;
        g[paramInt1] = str;
        if (b[paramInt1] != 0 && paramInt1 != l) {
          ao++;
          e[paramInt1] = 4;
          if (b != null)
            g[paramInt1] = g[paramInt1] + "&ctg=SC" + ((ao < 10) ? "0" : "") + ao; 
        } 
      } 
      return;
    } catch (Exception exception) {
      return;
    } 
  }
  
  private static void a(int paramInt1, String[] paramArrayOfString, int paramInt2, String paramString) {
    // Byte code:
    //   0: aload_1
    //   1: arraylength
    //   2: istore #4
    //   4: getstatic i.a : [[Ljava/lang/String;
    //   7: iload_0
    //   8: iload #4
    //   10: anewarray java/lang/String
    //   13: aastore
    //   14: getstatic i.a : [[I
    //   17: iload_0
    //   18: iload #4
    //   20: newarray int
    //   22: aastore
    //   23: getstatic i.b : [[I
    //   26: iload_0
    //   27: iload #4
    //   29: newarray int
    //   31: aastore
    //   32: iconst_0
    //   33: istore #5
    //   35: getstatic i.a : [Z
    //   38: iconst_0
    //   39: baload
    //   40: ifeq -> 44
    //   43: return
    //   44: ldc ''
    //   46: astore #6
    //   48: getstatic i.c : Z
    //   51: ifeq -> 138
    //   54: aload_3
    //   55: astore #8
    //   57: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   60: aload #8
    //   62: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   65: astore_3
    //   66: iload_0
    //   67: iconst_2
    //   68: if_icmpeq -> 79
    //   71: getstatic i.e : Ljava/lang/String;
    //   74: astore #6
    //   76: goto -> 138
    //   79: getstatic i.j : Ljava/lang/String;
    //   82: invokevirtual length : ()I
    //   85: ifle -> 120
    //   88: getstatic i.b : Z
    //   91: ifeq -> 120
    //   94: new java/lang/StringBuffer
    //   97: dup
    //   98: invokespecial <init> : ()V
    //   101: getstatic i.j : Ljava/lang/String;
    //   104: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   107: ldc '&ctg=XXXX'
    //   109: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   112: invokevirtual toString : ()Ljava/lang/String;
    //   115: astore #6
    //   117: goto -> 138
    //   120: getstatic i.j : Ljava/lang/String;
    //   123: invokevirtual length : ()I
    //   126: ifle -> 134
    //   129: getstatic i.j : Ljava/lang/String;
    //   132: astore #6
    //   134: goto -> 138
    //   137: pop
    //   138: iconst_0
    //   139: istore #7
    //   141: iload #7
    //   143: aload_1
    //   144: arraylength
    //   145: if_icmpge -> 438
    //   148: ldc ''
    //   150: astore #8
    //   152: iload_0
    //   153: iconst_2
    //   154: if_icmpeq -> 263
    //   157: iload #7
    //   159: iload #4
    //   161: iconst_1
    //   162: isub
    //   163: if_icmpne -> 263
    //   166: getstatic i.c : Z
    //   169: ifne -> 192
    //   172: getstatic i.a : [Ljava/lang/String;
    //   175: iload_0
    //   176: aaload
    //   177: astore #8
    //   179: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   182: aload #8
    //   184: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   187: astore #8
    //   189: goto -> 374
    //   192: getstatic i.j : Ljava/lang/String;
    //   195: invokevirtual length : ()I
    //   198: ifle -> 374
    //   201: aconst_null
    //   202: astore #8
    //   204: ldc 'IGP-CATEGORIES'
    //   206: astore #8
    //   208: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   211: aload #8
    //   213: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   216: dup
    //   217: astore #8
    //   219: aload_1
    //   220: iload #7
    //   222: aaload
    //   223: new java/lang/StringBuffer
    //   226: dup
    //   227: invokespecial <init> : ()V
    //   230: getstatic i.j : Ljava/lang/String;
    //   233: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   236: getstatic i.b : Z
    //   239: ifeq -> 247
    //   242: ldc '&ctg=XXXX'
    //   244: goto -> 249
    //   247: ldc ''
    //   249: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   252: invokevirtual toString : ()Ljava/lang/String;
    //   255: invokestatic a : (Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;
    //   258: astore #8
    //   260: goto -> 374
    //   263: getstatic i.c : Z
    //   266: ifeq -> 332
    //   269: aload_1
    //   270: iload #7
    //   272: aaload
    //   273: ldc 'GLDT'
    //   275: invokevirtual compareTo : (Ljava/lang/String;)I
    //   278: ifne -> 297
    //   281: aload_3
    //   282: aload_1
    //   283: iload #7
    //   285: aaload
    //   286: getstatic i.e : Ljava/lang/String;
    //   289: invokestatic a : (Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;
    //   292: astore #8
    //   294: goto -> 374
    //   297: aload_1
    //   298: iload #7
    //   300: aaload
    //   301: ldc 'CATALOG'
    //   303: invokevirtual compareTo : (Ljava/lang/String;)I
    //   306: ifne -> 317
    //   309: getstatic i.j : Ljava/lang/String;
    //   312: astore #8
    //   314: goto -> 374
    //   317: aload_3
    //   318: aload_1
    //   319: iload #7
    //   321: aaload
    //   322: aload #6
    //   324: invokestatic a : (Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;
    //   327: astore #8
    //   329: goto -> 374
    //   332: new java/lang/StringBuffer
    //   335: dup
    //   336: invokespecial <init> : ()V
    //   339: getstatic i.a : [Ljava/lang/String;
    //   342: iload_0
    //   343: aaload
    //   344: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   347: ldc '-'
    //   349: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   352: aload_1
    //   353: iload #7
    //   355: aaload
    //   356: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   359: invokevirtual toString : ()Ljava/lang/String;
    //   362: astore #8
    //   364: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   367: aload #8
    //   369: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   372: astore #8
    //   374: aload #8
    //   376: bipush #7
    //   378: invokestatic a : (Ljava/lang/String;I)Z
    //   381: ifeq -> 428
    //   384: getstatic i.a : [[Ljava/lang/String;
    //   387: iload_0
    //   388: aaload
    //   389: iload #5
    //   391: aload #8
    //   393: aastore
    //   394: getstatic i.a : [[I
    //   397: iload_0
    //   398: aaload
    //   399: iload #5
    //   401: iinc #5, 1
    //   404: iload #7
    //   406: iastore
    //   407: iload_2
    //   408: aload_1
    //   409: arraylength
    //   410: iconst_1
    //   411: isub
    //   412: isub
    //   413: iload #7
    //   415: iadd
    //   416: istore #8
    //   418: getstatic i.b : [[I
    //   421: iload_0
    //   422: aaload
    //   423: iload #7
    //   425: iload #8
    //   427: iastore
    //   428: goto -> 432
    //   431: pop
    //   432: iinc #7, 1
    //   435: goto -> 141
    //   438: iload #5
    //   440: ifle -> 460
    //   443: getstatic i.b : [Z
    //   446: getstatic i.m : I
    //   449: iload_0
    //   450: iadd
    //   451: iconst_1
    //   452: bastore
    //   453: getstatic i.d : [I
    //   456: iload_0
    //   457: iload #5
    //   459: iastore
    //   460: return
    // Exception table:
    //   from	to	target	type
    //   54	134	137	java/lang/Exception
    //   148	428	431	java/lang/Exception
  }
  
  private static String[] a(byte[] paramArrayOfbyte) {
    String[] arrayOfString = new String[a(paramArrayOfbyte)];
    for (byte b = 0; b < arrayOfString.length; b++) {
      int j = a(paramArrayOfbyte);
      arrayOfString[b] = new String(paramArrayOfbyte, L, j);
      L += j;
    } 
    return arrayOfString;
  }
  
  private static void b() {
    // Byte code:
    //   0: invokestatic b : ()Z
    //   3: dup
    //   4: istore_1
    //   5: ifne -> 13
    //   8: iconst_0
    //   9: putstatic i.h : Z
    //   12: return
    //   13: iconst_0
    //   14: invokestatic a : (I)[B
    //   17: dup
    //   18: astore_1
    //   19: invokestatic a : ([B)I
    //   22: pop
    //   23: aload_1
    //   24: invokestatic a : ([B)I
    //   27: istore_0
    //   28: getstatic i.L : I
    //   31: iload_0
    //   32: iadd
    //   33: putstatic i.L : I
    //   36: aload_1
    //   37: invokestatic a : ([B)[Ljava/lang/String;
    //   40: putstatic i.b : [Ljava/lang/String;
    //   43: aload_1
    //   44: invokestatic a : ([B)[Ljava/lang/String;
    //   47: astore_0
    //   48: aload_1
    //   49: invokestatic a : ([B)[Ljava/lang/String;
    //   52: putstatic i.c : [Ljava/lang/String;
    //   55: aload_1
    //   56: invokestatic a : ([B)[Ljava/lang/String;
    //   59: putstatic i.d : [Ljava/lang/String;
    //   62: aload_1
    //   63: invokestatic a : ([B)[Ljava/lang/String;
    //   66: putstatic i.e : [Ljava/lang/String;
    //   69: iconst_0
    //   70: istore_2
    //   71: iload_2
    //   72: getstatic i.a : [Z
    //   75: arraylength
    //   76: if_icmpge -> 103
    //   79: getstatic i.a : [Z
    //   82: iload_2
    //   83: aload_1
    //   84: invokestatic a : ([B)I
    //   87: iconst_1
    //   88: if_icmpne -> 95
    //   91: iconst_1
    //   92: goto -> 96
    //   95: iconst_0
    //   96: bastore
    //   97: iinc #2, 1
    //   100: goto -> 71
    //   103: aload_1
    //   104: invokestatic a : ([B)I
    //   107: istore_2
    //   108: new java/lang/String
    //   111: dup
    //   112: aload_1
    //   113: getstatic i.L : I
    //   116: iload_2
    //   117: invokespecial <init> : ([BII)V
    //   120: dup
    //   121: putstatic i.c : Ljava/lang/String;
    //   124: ldc '2.1z'
    //   126: invokevirtual equals : (Ljava/lang/Object;)Z
    //   129: ifeq -> 148
    //   132: iconst_2
    //   133: putstatic i.aI : I
    //   136: iconst_2
    //   137: putstatic i.O : I
    //   140: iconst_4
    //   141: putstatic i.P : I
    //   144: iconst_5
    //   145: putstatic i.Q : I
    //   148: getstatic i.c : Ljava/lang/String;
    //   151: getstatic i.a : Ljava/lang/String;
    //   154: invokevirtual startsWith : (Ljava/lang/String;)Z
    //   157: ifne -> 198
    //   160: new java/lang/StringBuffer
    //   163: dup
    //   164: invokespecial <init> : ()V
    //   167: ldc 'Invalid dataIGP file, dataIGP file IGP Version : '
    //   169: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   172: getstatic i.c : Ljava/lang/String;
    //   175: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   178: pop
    //   179: new java/lang/StringBuffer
    //   182: dup
    //   183: invokespecial <init> : ()V
    //   186: ldc 'IGP Class version : '
    //   188: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   191: getstatic i.a : Ljava/lang/String;
    //   194: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   197: pop
    //   198: goto -> 206
    //   201: pop
    //   202: iconst_0
    //   203: putstatic i.h : Z
    //   206: invokestatic a : ()V
    //   209: goto -> 218
    //   212: pop
    //   213: iconst_0
    //   214: putstatic i.h : Z
    //   217: return
    //   218: aload_0
    //   219: dup
    //   220: astore_1
    //   221: arraylength
    //   222: iconst_1
    //   223: isub
    //   224: ifle -> 234
    //   227: aload_1
    //   228: arraylength
    //   229: iconst_1
    //   230: isub
    //   231: goto -> 235
    //   234: iconst_0
    //   235: iconst_4
    //   236: iadd
    //   237: istore_1
    //   238: iinc #1, 1
    //   241: iload_1
    //   242: dup
    //   243: putstatic i.q : I
    //   246: iconst_1
    //   247: iadd
    //   248: dup
    //   249: putstatic i.r : I
    //   252: iconst_1
    //   253: iadd
    //   254: dup
    //   255: putstatic i.s : I
    //   258: iconst_1
    //   259: iadd
    //   260: dup
    //   261: putstatic i.t : I
    //   264: iconst_1
    //   265: iadd
    //   266: dup
    //   267: putstatic i.u : I
    //   270: iconst_1
    //   271: iadd
    //   272: dup
    //   273: putstatic i.v : I
    //   276: iconst_1
    //   277: iadd
    //   278: dup
    //   279: putstatic i.w : I
    //   282: iconst_1
    //   283: iadd
    //   284: dup
    //   285: putstatic i.x : I
    //   288: iconst_1
    //   289: iadd
    //   290: dup
    //   291: putstatic i.y : I
    //   294: iconst_1
    //   295: iadd
    //   296: dup
    //   297: putstatic i.z : I
    //   300: iconst_1
    //   301: iadd
    //   302: dup
    //   303: putstatic i.A : I
    //   306: iconst_1
    //   307: iadd
    //   308: dup
    //   309: putstatic i.B : I
    //   312: iconst_1
    //   313: iadd
    //   314: dup
    //   315: putstatic i.C : I
    //   318: istore_1
    //   319: getstatic i.c : [Ljava/lang/String;
    //   322: arraylength
    //   323: iconst_1
    //   324: if_icmple -> 347
    //   327: iload_1
    //   328: iconst_1
    //   329: iadd
    //   330: dup
    //   331: putstatic i.D : I
    //   334: getstatic i.c : [Ljava/lang/String;
    //   337: arraylength
    //   338: iconst_1
    //   339: isub
    //   340: iadd
    //   341: putstatic i.E : I
    //   344: goto -> 353
    //   347: iload_1
    //   348: iconst_1
    //   349: iadd
    //   350: putstatic i.E : I
    //   353: getstatic i.E : I
    //   356: istore_1
    //   357: getstatic i.d : [Ljava/lang/String;
    //   360: arraylength
    //   361: iconst_1
    //   362: if_icmple -> 385
    //   365: iload_1
    //   366: iconst_1
    //   367: iadd
    //   368: dup
    //   369: putstatic i.F : I
    //   372: getstatic i.d : [Ljava/lang/String;
    //   375: arraylength
    //   376: iconst_1
    //   377: isub
    //   378: iadd
    //   379: putstatic i.G : I
    //   382: goto -> 391
    //   385: iload_1
    //   386: iconst_1
    //   387: iadd
    //   388: putstatic i.G : I
    //   391: getstatic i.G : I
    //   394: dup
    //   395: istore_1
    //   396: iconst_1
    //   397: iadd
    //   398: dup
    //   399: putstatic i.H : I
    //   402: dup
    //   403: istore_1
    //   404: iconst_1
    //   405: iadd
    //   406: putstatic i.I : I
    //   409: aload_0
    //   410: arraylength
    //   411: dup
    //   412: putstatic i.U : I
    //   415: anewarray javax/microedition/lcdui/Image
    //   418: putstatic i.d : [Ljavax/microedition/lcdui/Image;
    //   421: getstatic i.U : I
    //   424: iconst_1
    //   425: iadd
    //   426: iconst_1
    //   427: iadd
    //   428: iconst_1
    //   429: iadd
    //   430: iconst_1
    //   431: iadd
    //   432: getstatic i.a : [Z
    //   435: iconst_0
    //   436: baload
    //   437: ifeq -> 444
    //   440: iconst_1
    //   441: goto -> 445
    //   444: iconst_0
    //   445: iadd
    //   446: putstatic i.V : I
    //   449: iconst_0
    //   450: istore_1
    //   451: iload_1
    //   452: getstatic i.a : [Z
    //   455: arraylength
    //   456: if_icmpge -> 504
    //   459: getstatic i.a : [Z
    //   462: iload_1
    //   463: baload
    //   464: ifeq -> 484
    //   467: getstatic i.a : [I
    //   470: iload_1
    //   471: getstatic i.k : I
    //   474: iconst_1
    //   475: iadd
    //   476: dup
    //   477: putstatic i.k : I
    //   480: iastore
    //   481: goto -> 498
    //   484: getstatic i.a : [I
    //   487: iload_1
    //   488: getstatic i.j : I
    //   491: iconst_1
    //   492: isub
    //   493: dup
    //   494: putstatic i.j : I
    //   497: iastore
    //   498: iinc #1, 1
    //   501: goto -> 451
    //   504: getstatic i.k : I
    //   507: iconst_1
    //   508: iadd
    //   509: dup
    //   510: putstatic i.k : I
    //   513: putstatic i.i : I
    //   516: getstatic i.V : I
    //   519: anewarray java/lang/String
    //   522: putstatic i.g : [Ljava/lang/String;
    //   525: getstatic i.V : I
    //   528: newarray boolean
    //   530: putstatic i.b : [Z
    //   533: getstatic i.V : I
    //   536: newarray int
    //   538: putstatic i.e : [I
    //   541: iconst_0
    //   542: istore_1
    //   543: iload_1
    //   544: getstatic i.b : [Z
    //   547: arraylength
    //   548: if_icmpge -> 563
    //   551: getstatic i.b : [Z
    //   554: iload_1
    //   555: iconst_0
    //   556: bastore
    //   557: iinc #1, 1
    //   560: goto -> 543
    //   563: getstatic i.U : I
    //   566: dup
    //   567: putstatic i.l : I
    //   570: iconst_1
    //   571: iadd
    //   572: dup
    //   573: putstatic i.m : I
    //   576: iconst_1
    //   577: iadd
    //   578: dup
    //   579: putstatic i.n : I
    //   582: iconst_1
    //   583: iadd
    //   584: dup
    //   585: putstatic i.o : I
    //   588: iconst_1
    //   589: iadd
    //   590: putstatic i.p : I
    //   593: iconst_3
    //   594: anewarray [Ljava/lang/String;
    //   597: putstatic i.a : [[Ljava/lang/String;
    //   600: iconst_3
    //   601: anewarray [I
    //   604: putstatic i.a : [[I
    //   607: iconst_3
    //   608: anewarray [I
    //   611: putstatic i.b : [[I
    //   614: iconst_3
    //   615: newarray int
    //   617: putstatic i.d : [I
    //   620: ldc 'URL-TEMPLATE-GAME'
    //   622: astore_2
    //   623: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   626: aload_2
    //   627: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   630: dup
    //   631: putstatic i.e : Ljava/lang/String;
    //   634: ifnull -> 666
    //   637: getstatic i.e : Ljava/lang/String;
    //   640: invokevirtual trim : ()Ljava/lang/String;
    //   643: putstatic i.e : Ljava/lang/String;
    //   646: iconst_1
    //   647: putstatic i.c : Z
    //   650: getstatic i.e : Ljava/lang/String;
    //   653: ldc 'ingameads.gameloft.com/redir'
    //   655: invokevirtual indexOf : (Ljava/lang/String;)I
    //   658: iconst_m1
    //   659: if_icmpeq -> 666
    //   662: iconst_1
    //   663: putstatic i.b : Z
    //   666: goto -> 670
    //   669: pop
    //   670: iconst_0
    //   671: istore_1
    //   672: iload_1
    //   673: getstatic i.U : I
    //   676: if_icmpge -> 699
    //   679: iload_1
    //   680: aload_0
    //   681: iload_1
    //   682: aaload
    //   683: bipush #7
    //   685: ldc 'IGP-PROMOS'
    //   687: getstatic i.e : Ljava/lang/String;
    //   690: invokestatic a : (ILjava/lang/String;ILjava/lang/String;Ljava/lang/String;)V
    //   693: iinc #1, 1
    //   696: goto -> 672
    //   699: aconst_null
    //   700: astore_1
    //   701: ldc 'URL-OPERATOR'
    //   703: astore_2
    //   704: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   707: aload_2
    //   708: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   711: invokevirtual trim : ()Ljava/lang/String;
    //   714: dup
    //   715: astore_1
    //   716: bipush #7
    //   718: invokestatic a : (Ljava/lang/String;I)Z
    //   721: ifeq -> 728
    //   724: aload_1
    //   725: putstatic i.j : Ljava/lang/String;
    //   728: ldc 'URL-PT'
    //   730: astore_2
    //   731: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   734: aload_2
    //   735: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   738: putstatic i.h : Ljava/lang/String;
    //   741: goto -> 745
    //   744: pop
    //   745: getstatic i.a : [Z
    //   748: iconst_0
    //   749: baload
    //   750: ifne -> 874
    //   753: getstatic i.c : Z
    //   756: ifeq -> 817
    //   759: getstatic i.j : Ljava/lang/String;
    //   762: bipush #7
    //   764: invokestatic a : (Ljava/lang/String;I)Z
    //   767: ifeq -> 874
    //   770: getstatic i.U : I
    //   773: ldc 'PROMO'
    //   775: bipush #7
    //   777: ldc 'IGP-CATEGORIES'
    //   779: new java/lang/StringBuffer
    //   782: dup
    //   783: invokespecial <init> : ()V
    //   786: getstatic i.j : Ljava/lang/String;
    //   789: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   792: getstatic i.b : Z
    //   795: ifeq -> 803
    //   798: ldc '&ctg=XXXX'
    //   800: goto -> 805
    //   803: ldc ''
    //   805: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   808: invokevirtual toString : ()Ljava/lang/String;
    //   811: invokestatic a : (ILjava/lang/String;ILjava/lang/String;Ljava/lang/String;)V
    //   814: goto -> 874
    //   817: ldc 'URL-PROMO'
    //   819: astore_2
    //   820: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   823: aload_2
    //   824: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   827: dup
    //   828: astore_1
    //   829: ifnull -> 874
    //   832: ldc 'URL-PROMO'
    //   834: astore_2
    //   835: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   838: aload_2
    //   839: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   842: bipush #7
    //   844: invokestatic a : (Ljava/lang/String;I)Z
    //   847: ifeq -> 874
    //   850: getstatic i.g : [Ljava/lang/String;
    //   853: getstatic i.l : I
    //   856: aload_1
    //   857: aastore
    //   858: getstatic i.b : [Z
    //   861: getstatic i.l : I
    //   864: iconst_1
    //   865: bastore
    //   866: getstatic i.e : [I
    //   869: getstatic i.l : I
    //   872: iconst_5
    //   873: iastore
    //   874: iconst_0
    //   875: getstatic i.c : [Ljava/lang/String;
    //   878: getstatic i.E : I
    //   881: ldc 'IGP-WN'
    //   883: invokestatic a : (I[Ljava/lang/String;ILjava/lang/String;)V
    //   886: iconst_1
    //   887: getstatic i.d : [Ljava/lang/String;
    //   890: getstatic i.G : I
    //   893: ldc 'IGP-BS'
    //   895: invokestatic a : (I[Ljava/lang/String;ILjava/lang/String;)V
    //   898: getstatic i.a : [Z
    //   901: iconst_0
    //   902: baload
    //   903: ifne -> 1044
    //   906: getstatic i.c : Z
    //   909: ifeq -> 972
    //   912: ldc 'IGP-CATEGORIES'
    //   914: astore_2
    //   915: getstatic i.a : Ljavax/microedition/midlet/MIDlet;
    //   918: aload_2
    //   919: invokevirtual getAppProperty : (Ljava/lang/String;)Ljava/lang/String;
    //   922: dup
    //   923: astore_1
    //   924: ldc 'OP'
    //   926: getstatic i.j : Ljava/lang/String;
    //   929: invokestatic a : (Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;
    //   932: bipush #7
    //   934: invokestatic a : (Ljava/lang/String;I)Z
    //   937: ifeq -> 969
    //   940: getstatic i.j : Ljava/lang/String;
    //   943: bipush #7
    //   945: invokestatic a : (Ljava/lang/String;I)Z
    //   948: ifeq -> 959
    //   951: getstatic i.b : [Z
    //   954: getstatic i.o : I
    //   957: iconst_1
    //   958: bastore
    //   959: getstatic i.g : [Ljava/lang/String;
    //   962: getstatic i.o : I
    //   965: getstatic i.j : Ljava/lang/String;
    //   968: aastore
    //   969: goto -> 1001
    //   972: getstatic i.j : Ljava/lang/String;
    //   975: bipush #7
    //   977: invokestatic a : (Ljava/lang/String;I)Z
    //   980: ifeq -> 1001
    //   983: getstatic i.g : [Ljava/lang/String;
    //   986: getstatic i.o : I
    //   989: getstatic i.j : Ljava/lang/String;
    //   992: aastore
    //   993: getstatic i.b : [Z
    //   996: getstatic i.o : I
    //   999: iconst_1
    //   1000: bastore
    //   1001: getstatic i.b : [Z
    //   1004: getstatic i.o : I
    //   1007: baload
    //   1008: ifeq -> 1044
    //   1011: getstatic i.b : Z
    //   1014: ifeq -> 1044
    //   1017: new java/lang/StringBuffer
    //   1020: dup
    //   1021: invokespecial <init> : ()V
    //   1024: getstatic i.g : [Ljava/lang/String;
    //   1027: getstatic i.o : I
    //   1030: dup2_x1
    //   1031: aaload
    //   1032: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   1035: ldc '&ctg=CCTL'
    //   1037: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   1040: invokevirtual toString : ()Ljava/lang/String;
    //   1043: aastore
    //   1044: getstatic i.a : [Z
    //   1047: iconst_0
    //   1048: baload
    //   1049: ifeq -> 1085
    //   1052: getstatic i.j : Ljava/lang/String;
    //   1055: bipush #7
    //   1057: invokestatic a : (Ljava/lang/String;I)Z
    //   1060: ifeq -> 1081
    //   1063: getstatic i.g : [Ljava/lang/String;
    //   1066: getstatic i.p : I
    //   1069: getstatic i.j : Ljava/lang/String;
    //   1072: aastore
    //   1073: getstatic i.b : [Z
    //   1076: getstatic i.p : I
    //   1079: iconst_1
    //   1080: bastore
    //   1081: goto -> 1085
    //   1084: pop
    //   1085: invokestatic b : ()I
    //   1088: dup
    //   1089: putstatic i.an : I
    //   1092: ifle -> 1099
    //   1095: iconst_1
    //   1096: putstatic i.h : Z
    //   1099: new java/lang/StringBuffer
    //   1102: dup
    //   1103: invokespecial <init> : ()V
    //   1106: ldc 'isAvailable = '
    //   1108: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   1111: getstatic i.h : Z
    //   1114: invokevirtual append : (Z)Ljava/lang/StringBuffer;
    //   1117: pop
    //   1118: return
    // Exception table:
    //   from	to	target	type
    //   0	12	212	java/lang/Exception
    //   13	209	212	java/lang/Exception
    //   103	198	201	java/lang/Exception
    //   620	666	669	java/lang/Exception
    //   701	741	744	java/lang/Exception
    //   1052	1081	1084	java/lang/Exception
  }
  
  public static int a() {
    return (h == null) ? -1 : ((b() > 0) ? 0 : -1);
  }
  
  public static boolean a() {
    return (a() != -1);
  }
  
  public static void a(String paramString, int paramInt) {
    RecordStore recordStore;
    (new StringBuffer()).append("enterIGP(loadingMsg = ").append(paramString).append(", appLanguage = ").append(0).append(" (").append(b[0]).append(")");
    d();
    n = false;
    paramInt = 0;
    paramString = paramString;
    if (paramInt >= 0 && paramInt < b.length) {
      av = (paramInt <= b.length) ? paramInt : 0;
      i = paramString;
      ab = -1;
      X = 0;
      aa = -1;
      Z = 0;
      ag = 0;
      ah = 0;
      c = (Image)new int[10];
      g = true;
      a = (Hashtable)Font.getFont(0, 0, 8);
      a = false;
      b = false;
      (new Thread(new i())).start();
    } 
    ac = 4;
    paramString = null;
    try {
      recordStore = RecordStore.openRecordStore("igp19", false);
    } catch (Exception exception) {
      try {
        recordStore = RecordStore.openRecordStore("igp19", true);
      } catch (Exception exception1) {}
    } 
    try {
      if (recordStore != null)
        recordStore.closeRecordStore(); 
    } catch (Exception exception) {}
    Z = c();
    if (f != null)
      a.setCommandListener((CommandListener)a); 
  }
  
  private static int b() {
    byte b1 = 0;
    for (byte b2 = 0; b2 < b.length; b2++) {
      if (b[b2] != 0)
        b1++; 
    } 
    return b1;
  }
  
  private static int c() {
    for (byte b = 0; b < b.length; b++) {
      if (b[b] != 0)
        return b; 
    } 
    return -1;
  }
  
  private static void c() {
    if (h == null)
      return; 
    int j;
    if ((j = h.length()) <= 0) {
      h = null;
      return;
    } 
    boolean bool = false;
    int k = 0;
    int m = 0;
    int n = 0;
    byte b1 = 1;
    String str = "";
    char[] arrayOfChar = (h = h.toUpperCase()).toCharArray();
    for (byte b2 = 0; b2 < j; b2++) {
      char c;
      if (((c = arrayOfChar[b2]) >= ' ' && c <= 'z') || c == '' || c == '\n') {
        if (c == '\n') {
          bool = true;
        } else if (b2 < j - 1 && c == '\\' && (arrayOfChar[b2 + 1] == 'n' || arrayOfChar[b2 + 1] == 'N')) {
          bool = true;
          b2++;
        } 
        if (bool) {
          if (str.length() > 0) {
            if (++b1 == 3) {
              str = null;
              break;
            } 
            str = str + '\n';
            m = 0;
          } else {
            str = str + "";
          } 
          bool = false;
        } else {
          str = str + c;
          m += a(c, P);
          if (c == ' ') {
            k = str.length() - 1;
            n = m;
          } 
        } 
        if (m >= aw)
          if (b1 < 3) {
            if (k == b2) {
              str = str + "\n";
              m = 0;
            } else if (k != 0) {
              str = str.substring(0, k) + "\n" + str.substring(k + 1, str.length());
              m -= n;
            } else {
              str = null;
              break;
            } 
            b1++;
          } else {
            str = null;
            break;
          }  
      } else {
        str = null;
        break;
      } 
    } 
    if (str != null && !a(str, 7))
      str = null; 
    h = str;
  }
  
  private static void a(int paramInt) {
    // Byte code:
    //   0: aconst_null
    //   1: astore_1
    //   2: iconst_0
    //   3: putstatic i.L : I
    //   6: iload_0
    //   7: tableswitch default -> 1258, -1 -> 60, 0 -> 120, 1 -> 125, 2 -> 742, 3 -> 947, 4 -> 977, 5 -> 1036, 6 -> 1094, 7 -> 1094, 8 -> 1198
    //   60: getstatic i.J : I
    //   63: anewarray javax/microedition/lcdui/Image
    //   66: putstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   69: getstatic i.V : I
    //   72: anewarray javax/microedition/lcdui/Image
    //   75: putstatic i.c : [Ljavax/microedition/lcdui/Image;
    //   78: iconst_3
    //   79: anewarray [Ljavax/microedition/lcdui/Image;
    //   82: dup
    //   83: putstatic i.a : [[Ljavax/microedition/lcdui/Image;
    //   86: iconst_0
    //   87: getstatic i.c : [Ljava/lang/String;
    //   90: arraylength
    //   91: anewarray javax/microedition/lcdui/Image
    //   94: aastore
    //   95: getstatic i.a : [[Ljavax/microedition/lcdui/Image;
    //   98: iconst_1
    //   99: getstatic i.d : [Ljava/lang/String;
    //   102: arraylength
    //   103: anewarray javax/microedition/lcdui/Image
    //   106: aastore
    //   107: getstatic i.a : [[Ljavax/microedition/lcdui/Image;
    //   110: iconst_2
    //   111: getstatic i.e : [Ljava/lang/String;
    //   114: arraylength
    //   115: anewarray javax/microedition/lcdui/Image
    //   118: aastore
    //   119: return
    //   120: invokestatic b : ()Z
    //   123: pop
    //   124: return
    //   125: iload_0
    //   126: invokestatic a : (I)[B
    //   129: astore_1
    //   130: iconst_0
    //   131: istore_2
    //   132: iload_2
    //   133: getstatic i.av : I
    //   136: if_icmpge -> 158
    //   139: aload_1
    //   140: invokestatic a : ([B)I
    //   143: istore_0
    //   144: getstatic i.L : I
    //   147: iload_0
    //   148: iadd
    //   149: putstatic i.L : I
    //   152: iinc #2, 1
    //   155: goto -> 132
    //   158: aload_1
    //   159: invokestatic a : ([B)I
    //   162: pop
    //   163: aload_1
    //   164: invokestatic a : ([B)I
    //   167: dup
    //   168: istore_0
    //   169: anewarray java/lang/String
    //   172: putstatic i.f : [Ljava/lang/String;
    //   175: iload_0
    //   176: newarray byte
    //   178: astore_2
    //   179: aload_1
    //   180: getstatic i.L : I
    //   183: aload_2
    //   184: iconst_0
    //   185: iload_0
    //   186: invokestatic arraycopy : (Ljava/lang/Object;ILjava/lang/Object;II)V
    //   189: getstatic i.L : I
    //   192: iload_0
    //   193: iadd
    //   194: putstatic i.L : I
    //   197: aload_1
    //   198: invokestatic a : ([B)I
    //   201: pop
    //   202: aload_1
    //   203: getstatic i.L : I
    //   206: dup
    //   207: iconst_1
    //   208: iadd
    //   209: putstatic i.L : I
    //   212: baload
    //   213: sipush #255
    //   216: iand
    //   217: aload_1
    //   218: getstatic i.L : I
    //   221: dup
    //   222: iconst_1
    //   223: iadd
    //   224: putstatic i.L : I
    //   227: baload
    //   228: sipush #255
    //   231: iand
    //   232: bipush #8
    //   234: ishl
    //   235: ior
    //   236: dup
    //   237: istore_3
    //   238: newarray short
    //   240: putstatic i.a : [S
    //   243: iconst_0
    //   244: istore #4
    //   246: iload #4
    //   248: iload_3
    //   249: iconst_1
    //   250: isub
    //   251: if_icmpge -> 301
    //   254: getstatic i.a : [S
    //   257: iload #4
    //   259: aload_1
    //   260: getstatic i.L : I
    //   263: dup
    //   264: iconst_1
    //   265: iadd
    //   266: putstatic i.L : I
    //   269: baload
    //   270: sipush #255
    //   273: iand
    //   274: aload_1
    //   275: getstatic i.L : I
    //   278: dup
    //   279: iconst_1
    //   280: iadd
    //   281: putstatic i.L : I
    //   284: baload
    //   285: sipush #255
    //   288: iand
    //   289: bipush #8
    //   291: ishl
    //   292: iadd
    //   293: i2s
    //   294: sastore
    //   295: iinc #4, 1
    //   298: goto -> 246
    //   301: getstatic i.a : [S
    //   304: iload_3
    //   305: iconst_1
    //   306: isub
    //   307: iload_0
    //   308: i2s
    //   309: sastore
    //   310: iconst_0
    //   311: istore #4
    //   313: iload #4
    //   315: iload_3
    //   316: if_icmpge -> 647
    //   319: iload #4
    //   321: ifne -> 328
    //   324: iconst_0
    //   325: goto -> 339
    //   328: getstatic i.a : [S
    //   331: iload #4
    //   333: iconst_1
    //   334: isub
    //   335: saload
    //   336: ldc 65535
    //   338: iand
    //   339: istore_0
    //   340: getstatic i.a : [S
    //   343: iload #4
    //   345: saload
    //   346: ldc 65535
    //   348: iand
    //   349: iload_0
    //   350: isub
    //   351: dup
    //   352: istore #5
    //   354: ifeq -> 641
    //   357: new java/lang/StringBuffer
    //   360: dup
    //   361: iload #5
    //   363: iconst_2
    //   364: idiv
    //   365: iconst_2
    //   366: iadd
    //   367: invokespecial <init> : (I)V
    //   370: astore #6
    //   372: iload_0
    //   373: istore #7
    //   375: iload #7
    //   377: iload_0
    //   378: iload #5
    //   380: iadd
    //   381: if_icmpge -> 637
    //   384: aload_2
    //   385: iload #7
    //   387: baload
    //   388: sipush #128
    //   391: iand
    //   392: ifne -> 416
    //   395: aload #6
    //   397: aload_2
    //   398: iload #7
    //   400: iinc #7, 1
    //   403: baload
    //   404: sipush #255
    //   407: iand
    //   408: i2c
    //   409: invokevirtual append : (C)Ljava/lang/StringBuffer;
    //   412: pop
    //   413: goto -> 620
    //   416: aload_2
    //   417: iload #7
    //   419: baload
    //   420: sipush #224
    //   423: iand
    //   424: sipush #192
    //   427: if_icmpne -> 499
    //   430: iload #7
    //   432: iconst_1
    //   433: iadd
    //   434: iload_0
    //   435: iload #5
    //   437: iadd
    //   438: if_icmpge -> 457
    //   441: aload_2
    //   442: iload #7
    //   444: iconst_1
    //   445: iadd
    //   446: baload
    //   447: sipush #192
    //   450: iand
    //   451: sipush #128
    //   454: if_icmpeq -> 465
    //   457: new java/lang/Exception
    //   460: dup
    //   461: invokespecial <init> : ()V
    //   464: athrow
    //   465: aload #6
    //   467: aload_2
    //   468: iload #7
    //   470: iinc #7, 1
    //   473: baload
    //   474: bipush #31
    //   476: iand
    //   477: bipush #6
    //   479: ishl
    //   480: aload_2
    //   481: iload #7
    //   483: iinc #7, 1
    //   486: baload
    //   487: bipush #63
    //   489: iand
    //   490: ior
    //   491: i2c
    //   492: invokevirtual append : (C)Ljava/lang/StringBuffer;
    //   495: pop
    //   496: goto -> 620
    //   499: aload_2
    //   500: iload #7
    //   502: baload
    //   503: sipush #240
    //   506: iand
    //   507: sipush #224
    //   510: if_icmpne -> 612
    //   513: iload #7
    //   515: iconst_2
    //   516: iadd
    //   517: iload_0
    //   518: iload #5
    //   520: iadd
    //   521: if_icmpge -> 556
    //   524: aload_2
    //   525: iload #7
    //   527: iconst_1
    //   528: iadd
    //   529: baload
    //   530: sipush #192
    //   533: iand
    //   534: sipush #128
    //   537: if_icmpne -> 556
    //   540: aload_2
    //   541: iload #7
    //   543: iconst_2
    //   544: iadd
    //   545: baload
    //   546: sipush #192
    //   549: iand
    //   550: sipush #128
    //   553: if_icmpeq -> 564
    //   556: new java/lang/Exception
    //   559: dup
    //   560: invokespecial <init> : ()V
    //   563: athrow
    //   564: aload #6
    //   566: aload_2
    //   567: iload #7
    //   569: iinc #7, 1
    //   572: baload
    //   573: bipush #15
    //   575: iand
    //   576: bipush #12
    //   578: ishl
    //   579: aload_2
    //   580: iload #7
    //   582: iinc #7, 1
    //   585: baload
    //   586: bipush #63
    //   588: iand
    //   589: bipush #6
    //   591: ishl
    //   592: ior
    //   593: aload_2
    //   594: iload #7
    //   596: iinc #7, 1
    //   599: baload
    //   600: bipush #63
    //   602: iand
    //   603: ior
    //   604: i2c
    //   605: invokevirtual append : (C)Ljava/lang/StringBuffer;
    //   608: pop
    //   609: goto -> 620
    //   612: new java/lang/Exception
    //   615: dup
    //   616: invokespecial <init> : ()V
    //   619: athrow
    //   620: getstatic i.f : [Ljava/lang/String;
    //   623: iload #4
    //   625: aload #6
    //   627: invokevirtual toString : ()Ljava/lang/String;
    //   630: invokevirtual toUpperCase : ()Ljava/lang/String;
    //   633: aastore
    //   634: goto -> 375
    //   637: goto -> 641
    //   640: pop
    //   641: iinc #4, 1
    //   644: goto -> 313
    //   647: getstatic i.f : Z
    //   650: ifeq -> 1294
    //   653: new javax/microedition/lcdui/Command
    //   656: dup
    //   657: getstatic i.w : I
    //   660: invokestatic a : (I)Ljava/lang/String;
    //   663: iconst_4
    //   664: iconst_1
    //   665: invokespecial <init> : (Ljava/lang/String;II)V
    //   668: putstatic i.a : Ljavax/microedition/lcdui/Command;
    //   671: new javax/microedition/lcdui/Command
    //   674: dup
    //   675: getstatic i.x : I
    //   678: invokestatic a : (I)Ljava/lang/String;
    //   681: iconst_2
    //   682: iconst_1
    //   683: invokespecial <init> : (Ljava/lang/String;II)V
    //   686: putstatic i.b : Ljavax/microedition/lcdui/Command;
    //   689: iconst_1
    //   690: iconst_1
    //   691: istore_0
    //   692: istore_0
    //   693: getstatic i.b : Ljavax/microedition/lcdui/Command;
    //   696: ifnull -> 708
    //   699: getstatic i.a : Ljavax/microedition/lcdui/Canvas;
    //   702: getstatic i.b : Ljavax/microedition/lcdui/Command;
    //   705: invokevirtual removeCommand : (Ljavax/microedition/lcdui/Command;)V
    //   708: getstatic i.a : Ljavax/microedition/lcdui/Command;
    //   711: ifnull -> 723
    //   714: getstatic i.a : Ljavax/microedition/lcdui/Canvas;
    //   717: getstatic i.a : Ljavax/microedition/lcdui/Command;
    //   720: invokevirtual removeCommand : (Ljavax/microedition/lcdui/Command;)V
    //   723: getstatic i.a : Ljavax/microedition/lcdui/Canvas;
    //   726: getstatic i.a : Ljavax/microedition/lcdui/Command;
    //   729: invokevirtual addCommand : (Ljavax/microedition/lcdui/Command;)V
    //   732: getstatic i.a : Ljavax/microedition/lcdui/Canvas;
    //   735: getstatic i.b : Ljavax/microedition/lcdui/Command;
    //   738: invokevirtual addCommand : (Ljavax/microedition/lcdui/Command;)V
    //   741: return
    //   742: iconst_3
    //   743: anewarray javax/microedition/lcdui/Image
    //   746: putstatic i.a : [Ljavax/microedition/lcdui/Image;
    //   749: iload_0
    //   750: invokestatic a : (I)[B
    //   753: dup
    //   754: astore_1
    //   755: arraylength
    //   756: newarray byte
    //   758: astore #4
    //   760: aload_1
    //   761: iconst_0
    //   762: aload #4
    //   764: iconst_0
    //   765: aload_1
    //   766: arraylength
    //   767: invokestatic arraycopy : (Ljava/lang/Object;ILjava/lang/Object;II)V
    //   770: aload_1
    //   771: invokestatic a : ([B)I
    //   774: istore_0
    //   775: iconst_0
    //   776: putstatic i.L : I
    //   779: getstatic i.a : [Ljavax/microedition/lcdui/Image;
    //   782: iconst_0
    //   783: aload_1
    //   784: invokestatic a : ([B)Ljavax/microedition/lcdui/Image;
    //   787: aastore
    //   788: getstatic i.a : [Ljavax/microedition/lcdui/Image;
    //   791: iconst_1
    //   792: aload #4
    //   794: iconst_2
    //   795: iload_0
    //   796: iconst_1
    //   797: ldc 46319
    //   799: invokestatic a : ([BIIII)Ljavax/microedition/lcdui/Image;
    //   802: aastore
    //   803: getstatic i.a : [Ljavax/microedition/lcdui/Image;
    //   806: iconst_2
    //   807: aload #4
    //   809: iconst_2
    //   810: iload_0
    //   811: iconst_1
    //   812: ldc 16711680
    //   814: invokestatic a : ([BIIII)Ljavax/microedition/lcdui/Image;
    //   817: aastore
    //   818: aload_1
    //   819: invokestatic a : ([B)I
    //   822: istore #5
    //   824: aload_1
    //   825: invokestatic a : ([B)I
    //   828: dup
    //   829: istore #6
    //   831: iconst_1
    //   832: iadd
    //   833: iconst_4
    //   834: getstatic i.aI : I
    //   837: iadd
    //   838: imul
    //   839: newarray byte
    //   841: putstatic i.a : [B
    //   844: iload #5
    //   846: bipush #6
    //   848: getstatic i.aI : I
    //   851: iadd
    //   852: idiv
    //   853: istore #7
    //   855: iconst_0
    //   856: istore_2
    //   857: iload_2
    //   858: iload #7
    //   860: if_icmpge -> 910
    //   863: aload_1
    //   864: invokestatic a : ([B)I
    //   867: dup
    //   868: istore_0
    //   869: iconst_4
    //   870: getstatic i.aI : I
    //   873: iadd
    //   874: imul
    //   875: istore_0
    //   876: aload_1
    //   877: getstatic i.L : I
    //   880: getstatic i.a : [B
    //   883: iload_0
    //   884: iconst_4
    //   885: getstatic i.aI : I
    //   888: iadd
    //   889: invokestatic arraycopy : (Ljava/lang/Object;ILjava/lang/Object;II)V
    //   892: getstatic i.L : I
    //   895: iconst_4
    //   896: getstatic i.aI : I
    //   899: iadd
    //   900: iadd
    //   901: putstatic i.L : I
    //   904: iinc #2, 1
    //   907: goto -> 857
    //   910: getstatic i.a : [B
    //   913: bipush #32
    //   915: iconst_4
    //   916: getstatic i.aI : I
    //   919: iadd
    //   920: imul
    //   921: getstatic i.Q : I
    //   924: iadd
    //   925: baload
    //   926: dup
    //   927: putstatic i.M : I
    //   930: bipush #13
    //   932: if_icmpne -> 939
    //   935: iconst_0
    //   936: goto -> 940
    //   939: iconst_m1
    //   940: putstatic i.h : I
    //   943: invokestatic c : ()V
    //   946: return
    //   947: iload_0
    //   948: invokestatic a : (I)[B
    //   951: astore_1
    //   952: iconst_0
    //   953: istore_2
    //   954: iload_2
    //   955: getstatic i.J : I
    //   958: if_icmpge -> 976
    //   961: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   964: iload_2
    //   965: aload_1
    //   966: invokestatic a : ([B)Ljavax/microedition/lcdui/Image;
    //   969: aastore
    //   970: iinc #2, 1
    //   973: goto -> 954
    //   976: return
    //   977: iload_0
    //   978: invokestatic a : (I)[B
    //   981: astore_1
    //   982: iconst_0
    //   983: putstatic i.L : I
    //   986: iconst_0
    //   987: istore_2
    //   988: iload_2
    //   989: getstatic i.Z : I
    //   992: if_icmpgt -> 1035
    //   995: iload_2
    //   996: getstatic i.Z : I
    //   999: if_icmpne -> 1016
    //   1002: getstatic i.c : [Ljavax/microedition/lcdui/Image;
    //   1005: getstatic i.Z : I
    //   1008: aload_1
    //   1009: invokestatic a : ([B)Ljavax/microedition/lcdui/Image;
    //   1012: aastore
    //   1013: goto -> 1029
    //   1016: aload_1
    //   1017: invokestatic a : ([B)I
    //   1020: istore_0
    //   1021: getstatic i.L : I
    //   1024: iload_0
    //   1025: iadd
    //   1026: putstatic i.L : I
    //   1029: iinc #2, 1
    //   1032: goto -> 988
    //   1035: return
    //   1036: iload_0
    //   1037: invokestatic a : (I)[B
    //   1040: dup
    //   1041: astore_1
    //   1042: invokestatic a : ([B)[B
    //   1045: astore_2
    //   1046: getstatic i.c : [Ljavax/microedition/lcdui/Image;
    //   1049: getstatic i.l : I
    //   1052: aload_2
    //   1053: iconst_0
    //   1054: aload_2
    //   1055: arraylength
    //   1056: istore_3
    //   1057: istore_2
    //   1058: dup
    //   1059: astore_0
    //   1060: iload_2
    //   1061: iload_3
    //   1062: invokestatic createImage : ([BII)Ljavax/microedition/lcdui/Image;
    //   1065: aastore
    //   1066: iconst_0
    //   1067: istore_2
    //   1068: iload_2
    //   1069: getstatic i.av : I
    //   1072: if_icmpge -> 1086
    //   1075: aload_1
    //   1076: invokestatic a : ([B)Ljavax/microedition/lcdui/Image;
    //   1079: pop
    //   1080: iinc #2, 1
    //   1083: goto -> 1068
    //   1086: aload_1
    //   1087: invokestatic a : ([B)Ljavax/microedition/lcdui/Image;
    //   1090: putstatic i.a : Ljavax/microedition/lcdui/Image;
    //   1093: return
    //   1094: iload_0
    //   1095: bipush #6
    //   1097: if_icmpne -> 1107
    //   1100: getstatic i.c : [Ljava/lang/String;
    //   1103: arraylength
    //   1104: goto -> 1111
    //   1107: getstatic i.d : [Ljava/lang/String;
    //   1110: arraylength
    //   1111: iconst_1
    //   1112: isub
    //   1113: istore_2
    //   1114: iload_0
    //   1115: bipush #6
    //   1117: if_icmpne -> 1124
    //   1120: iconst_0
    //   1121: goto -> 1125
    //   1124: iconst_1
    //   1125: istore_3
    //   1126: iload_0
    //   1127: invokestatic a : (I)[B
    //   1130: astore_1
    //   1131: iconst_0
    //   1132: istore #4
    //   1134: iload #4
    //   1136: iload_2
    //   1137: if_icmpge -> 1158
    //   1140: getstatic i.a : [[Ljavax/microedition/lcdui/Image;
    //   1143: iload_3
    //   1144: aaload
    //   1145: iload #4
    //   1147: aload_1
    //   1148: invokestatic a : ([B)Ljavax/microedition/lcdui/Image;
    //   1151: aastore
    //   1152: iinc #4, 1
    //   1155: goto -> 1134
    //   1158: getstatic i.a : [[Ljavax/microedition/lcdui/Image;
    //   1161: iload_3
    //   1162: aaload
    //   1163: iload #4
    //   1165: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   1168: bipush #11
    //   1170: aaload
    //   1171: aastore
    //   1172: getstatic i.c : [Ljavax/microedition/lcdui/Image;
    //   1175: iload_0
    //   1176: bipush #6
    //   1178: if_icmpne -> 1187
    //   1181: getstatic i.m : I
    //   1184: goto -> 1190
    //   1187: getstatic i.n : I
    //   1190: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   1193: bipush #10
    //   1195: aaload
    //   1196: aastore
    //   1197: return
    //   1198: iload_0
    //   1199: invokestatic a : (I)[B
    //   1202: astore_1
    //   1203: getstatic i.c : [Ljavax/microedition/lcdui/Image;
    //   1206: getstatic i.o : I
    //   1209: aload_1
    //   1210: invokestatic a : ([B)Ljavax/microedition/lcdui/Image;
    //   1213: aastore
    //   1214: getstatic i.b : [Ljava/lang/String;
    //   1217: getstatic i.av : I
    //   1220: aaload
    //   1221: ldc 'JP'
    //   1223: invokevirtual equals : (Ljava/lang/Object;)Z
    //   1226: ifne -> 1244
    //   1229: getstatic i.b : [Ljava/lang/String;
    //   1232: getstatic i.av : I
    //   1235: aaload
    //   1236: ldc 'DOCOMO'
    //   1238: invokevirtual equals : (Ljava/lang/Object;)Z
    //   1241: ifeq -> 1294
    //   1244: getstatic i.b : Ljavax/microedition/lcdui/Image;
    //   1247: ifnonnull -> 1294
    //   1250: aload_1
    //   1251: invokestatic a : ([B)Ljavax/microedition/lcdui/Image;
    //   1254: putstatic i.b : Ljavax/microedition/lcdui/Image;
    //   1257: return
    //   1258: iload_0
    //   1259: getstatic i.a : [I
    //   1262: iconst_0
    //   1263: iaload
    //   1264: if_icmpne -> 1284
    //   1267: iload_0
    //   1268: invokestatic a : (I)[B
    //   1271: astore_1
    //   1272: getstatic i.c : [Ljavax/microedition/lcdui/Image;
    //   1275: getstatic i.p : I
    //   1278: aload_1
    //   1279: invokestatic a : ([B)Ljavax/microedition/lcdui/Image;
    //   1282: aastore
    //   1283: return
    //   1284: iload_0
    //   1285: getstatic i.i : I
    //   1288: if_icmpne -> 1294
    //   1291: invokestatic a : ()V
    //   1294: return
    // Exception table:
    //   from	to	target	type
    //   357	637	640	java/lang/Exception
  }
  
  private static void b(boolean paramBoolean) {
    byte b;
    for (b = 0; b < a.length; b++) {
      if (a[b] != null)
        for (byte b1 = 0; b1 < (a[b]).length; b1++)
          a[b][b1] = null;  
    } 
    for (b = 0; b < c.length; b++)
      c[b] = null; 
    a = null;
    b = null;
    if (paramBoolean) {
      a();
      a = null;
      a = null;
      for (b = 0; b < J; b++)
        b[b] = null; 
      b = null;
      a = null;
      f = null;
      c = null;
      i = null;
      c = null;
      a = null;
      c = null;
      d = null;
      e = null;
      f = null;
      g = null;
      h = null;
      i = null;
      j = null;
      k = null;
      l = null;
      m = null;
      n = null;
      p = null;
      o = null;
      for (b = 0; b < d.length; b++)
        d[b] = null; 
    } 
    System.gc();
  }
  
  public static void a(boolean paramBoolean) {
    if (paramBoolean) {
      if (X == 0 || X == 2) {
        aa = X;
        X = 5;
      } 
      d();
      return;
    } 
    if (X == 5) {
      X = aa;
      ab = -1;
    } 
  }
  
  public static boolean a(int paramInt) {
    String str;
    Hashtable hashtable;
    int j;
    if (h == null)
      return true; 
    if (l) {
      l = false;
    } else {
      Y = paramInt;
    } 
    switch (X) {
      case 0:
        if (ab >= ac) {
          f();
          X = 1;
          e();
        } else {
          a(ab);
        } 
        ab++;
        break;
      case 1:
        switch (Y) {
          case 26:
            X = 4;
            break;
          case 23:
            if (an > 1) {
              if (Z == 0) {
                Z = V - 1;
              } else {
                Z--;
              } 
              while (b[Z] == 0) {
                if (Z == 0) {
                  Z = V - 1;
                  continue;
                } 
                Z--;
              } 
              d = true;
            } else {
              break;
            } 
          case 24:
            if (an > 1) {
              if (d == null) {
                if (Z == V - 1) {
                  Z = 0;
                } else {
                  Z++;
                } 
                while (b[Z] == 0) {
                  if (Z == V - 1) {
                    Z = 0;
                    continue;
                  } 
                  Z++;
                } 
                e = true;
              } 
              ag = 0;
              ah = 0;
              e();
            } 
            break;
          case 32:
            if (k && ah < ae - 1 && ++ah - ag >= af)
              ag++; 
            break;
          case 21:
            if (k && ah > 0 && --ah - ag < 0)
              ag--; 
            break;
          case 25:
          case 27:
            X = 6;
            break;
        } 
        break;
      case 6:
        str = null;
        str = g[Z];
        if (k)
          hashtable = a[ad][ah]; 
        if (hashtable != null && hashtable.length() > 0) {
          String str1;
          if (b != null) {
            int k;
            if ((k = hashtable.indexOf("&lg=")) == -1) {
              str1 = hashtable + "&lg=" + b[av];
            } else {
              str1 = str1.substring(0, k) + "&lg=" + b[av] + str1.substring(k + "&lg=".length() + 2);
            } 
          } 
          g = (String[])str1;
        } 
        break;
      case 2:
        b(false);
        b();
        j = Z;
        a(ab = (e[j] == 4) ? e[j] : ((j == l) ? 5 : ((j == m) ? 6 : ((j == n) ? 7 : ((j == o) ? 8 : ((j == p) ? a[0] : -1))))));
        a();
        f();
        X = 1;
        break;
      case 3:
        switch (Y) {
          case 26:
            X = 1;
            f = null;
            break;
          case 25:
            g = null;
            break;
        } 
        break;
      case 4:
        b(true);
        if (f != null) {
          a.setCommandListener((CommandListener)a);
          if (b != null) {
            a.removeCommand((Command)b);
            b = null;
          } 
          if (a != null) {
            a.removeCommand((Command)a);
            a = null;
          } 
        } 
        g = false;
        return true;
    } 
    return false;
  }
  
  public static void a(int paramInt1, int paramInt2) {
    if ((paramInt1 = b(paramInt1, paramInt2)) != 0) {
      Y = paramInt1;
      l = true;
    } 
    aA = 0;
    m = false;
  }
  
  public static void b(int paramInt1, int paramInt2) {
    if ((paramInt1 = b(paramInt1, paramInt2)) != 0)
      aA = paramInt1; 
  }
  
  public static void c(int paramInt1, int paramInt2) {
    Y = 0;
    aA = 0;
    m = false;
    b(paramInt1, paramInt2);
  }
  
  private static int b(int paramInt1, int paramInt2) {
    if (paramInt1 < 1 || paramInt2 < 1)
      return 0; 
    if (X == 0 || g == null)
      return 0; 
    if (k) {
      int i1 = ax * 5 / 100;
      i1 = i1 + 1 + b[5].getWidth();
      int i2 = aw / 100;
      int i3 = i1 + a[ad][0].getWidth() + i2;
      i2 *= 3;
      boolean bool = (paramInt1 > aj + i2 && paramInt1 < aj + al - i2) ? true : false;
      for (i1 = ag; i1 < ag + af; i1++) {
        if (bool && paramInt2 > aF + am * (i1 - ag) && paramInt2 < aF + am * (i1 - ag) + am) {
          if (ah == i1)
            return 25; 
          ah = i1;
          return 0;
        } 
      } 
      if (bool)
        bool = (paramInt1 > b[12].getWidth() * 3 / 2 + 2 && paramInt1 < aw - b[12].getWidth() * 3 / 2 - 2) ? true : false; 
      if (af < ae && bool) {
        if (ah > 0 && paramInt2 > aG - (i3 - 2) / 2 && paramInt2 < aG + i3 - 2)
          return 21; 
        if (ah < ae - 1 && paramInt2 > aH - (i3 - 2) / 2 && paramInt2 < aH + i3 - 2)
          return 32; 
      } 
    } else {
      if (paramInt1 > at && paramInt1 < at + ar && paramInt2 > au && paramInt2 < au + as)
        return 27; 
      if (paramInt1 > aB && paramInt1 < aB + aD && paramInt2 > aC && paramInt2 < aC + aE)
        return 27; 
    } 
    int j = aw - b[7].getWidth();
    int k = (ax >> 1) - b[7].getHeight();
    int m = b[7].getHeight() << 1;
    int n = b[7].getWidth() << 1;
    if (paramInt2 > k && paramInt2 < k + m) {
      if (paramInt1 > 0 && paramInt1 < n + 0)
        return 23; 
      if (paramInt1 > j - n / 2 && paramInt1 < j + n)
        return 24; 
    } 
    if (f != null)
      return 0; 
    if (paramInt2 >= ax - (b[13].getHeight() << 1) && paramInt2 <= ax) {
      if (paramInt1 > c && paramInt1 < (b[13].getWidth() << 1) + c) {
        m = true;
        return 25;
      } 
      if (paramInt1 > aw - d - (b[13].getWidth() << 1) && paramInt1 < aw - d)
        return 26; 
    } 
    return 0;
  }
  
  private static void d() {
    Y = 0;
    aA = 0;
    l = true;
    m = false;
  }
  
  private static void e() {
    X = 2;
    ap = Z;
    ah = 0;
    ae = 0;
    ag = 0;
    k = false;
    j = (g[Z] != null && g[Z].length() > 0 && g[Z].compareTo("DEL") != 0) ? 1 : 0;
    if (Z == m) {
      ad = 0;
      k = true;
      j = Character.MIN_VALUE;
    } 
    if (Z == n) {
      ad = 1;
      k = true;
      j = Character.MIN_VALUE;
    } 
    if (Z == o || Z == p)
      j = '\001'; 
    aq = y;
    if (e[Z] == 4)
      aq = z; 
    if (k)
      ae = d[ad]; 
  }
  
  public static void a(Graphics paramGraphics) {
    int j;
    int k;
    int m;
    Graphics graphics2;
    int n;
    int i1;
    int i2;
    int i3;
    int[] arrayOfInt;
    byte b;
    if (h == null)
      return; 
    Graphics graphics1 = paramGraphics;
    b(paramGraphics, 0, 0, aw, ax);
    b(graphics1, 0, 0, aw, ax);
    switch (X) {
      case 0:
        paramGraphics.setColor(0);
        paramGraphics.fillRect(0, 0, aw, ax);
        a(paramGraphics, az, aw * 3 / 4, ab, ac);
        graphics1.setColor(0);
        graphics1.fillRect(0, 0, aw, ax);
        a(graphics1, az, aw * 3 / 4, ab, ac);
        if (i != null && !i.trim().equals("")) {
          paramGraphics.setColor(16777215);
          paramGraphics.setFont((Font)a);
          paramGraphics.drawString(i, ay, az - 5, 33);
          graphics1.setColor(16777215);
          graphics1.setFont((Font)a);
          graphics1.drawString(i, ay, az - 5, 33);
          return;
        } 
        break;
      case 1:
        b(graphics1);
        if (System.currentTimeMillis() % 1000L > 500L || (aA == 27 && !m)) {
          c(paramGraphics);
          c(graphics1);
          return;
        } 
        break;
      case 2:
        k = a.getHeight();
        paramGraphics.setColor(255);
        paramGraphics.fillRect(0, az - k - 5, aw, k << 1);
        graphics1.setColor(255);
        graphics1.fillRect(0, az - k - 5, aw, k << 1);
        m = R;
        R = 0;
        a(I, paramGraphics, ay, az - k, 65);
        a(I, graphics1, ay, az - k, 65);
        R = m;
        return;
      case 5:
        return;
      case 3:
        b(graphics1);
        j = ax * 40 / 100;
        k = aw;
        i3 = -220209185;
        i2 = ax - (j << 1);
        i1 = k;
        n = j;
        m = 0;
        graphics2 = paramGraphics;
        arrayOfInt = new int[i1 * i2];
        for (b = 0; b < arrayOfInt.length; b++)
          arrayOfInt[b] = i3; 
        graphics2.drawRGB(arrayOfInt, 0, i1, 0, n, i1, i2, true);
        paramGraphics.setColor(39423);
        paramGraphics.drawRect(0, j, k - 1, ax - (j << 1) - 1);
        paramGraphics.drawRect(1, j + 1, k - 3, ax - (j << 1) - 3);
        a(C, paramGraphics, ay, az, 3);
        d(paramGraphics);
        break;
    } 
  }
  
  private static void b(Graphics paramGraphics) {
    a = true;
    a(aq, (Graphics)null, 0, 0, 3);
    int j = a(32, P) / 2;
    int k = a(32, Q) / 3;
    ar = T + j;
    as = S + k;
    if ((S + as) % 2 != 0)
      as++; 
    at = ay - ar / 2;
    if (e[Z] == 4 || Z == p) {
      au = f - as / 2;
    } else if (Z == l || Z == o) {
      boolean bool = false;
      int m = (aw - ar) / 2 - ((b[12] != null) ? b[12].getWidth() : 0);
      if (2 > m || 2 > m)
        bool = true; 
      au = g - as / 2;
      if (bool)
        au -= b[12].getHeight() + b[12].getHeight() / 2; 
    } 
    if (a[0] != null && Z == p)
      au = ax * 80 / 100; 
    paramGraphics.setColor(16777215);
    if (a[0] != null)
      paramGraphics.setColor(0); 
    paramGraphics.fillRect(0, 0, aw, ax);
    if (k) {
      Graphics graphics = paramGraphics;
      int[] arrayOfInt = e;
      if (ax > 128) {
        a(graphics, c[Z], ay, e, 17);
        n = arrayOfInt + c[Z].getHeight();
      } 
      int i1 = n;
      R = 2;
      a(ap, graphics, ay, i1, 17);
      int i2 = Math.max(2 * M, a[ad][a[ad][0]].getHeight());
      a = true;
      a(ap, (Graphics)null, 0, 0, 0);
      int i3 = i1 + S;
      int n = ax * 7 / 100;
      int i4 = ax / 2 - i3 << 1;
      int m = ax - b[12].getHeight() - 2 - i3;
      af = ae;
      if (i4 / i2 >= ae) {
        i3 = i3 + i4 / 2 - af * i2 / 2;
      } else {
        if (m / i2 < ae)
          af = (m - i1 * 2) / i2; 
        i3 = i3 + m / 2 - af * i2 / 2;
      } 
      m = i3;
      if (af < ae) {
        i4 = 16777215;
        if (ah > 0) {
          if (aA == 21)
            i4 = 46319; 
          a(graphics, ay, m - i1, n, i4, true, false);
          aG = m - i1;
        } 
        i4 = 16777215;
        if (ah != ae - 1) {
          if (aA == 32)
            i4 = 46319; 
          a(graphics, ay, m + af * i2 + i1, n, i4, true, true);
          aH = m + af * i2;
        } 
      } 
      m = i3 + i2 / 2 + 1;
      al = aw - 2 * b[5].getWidth() + b[5].getWidth() / 4;
      if (aw > ax)
        al -= b[5].getWidth() / 2; 
      aj = (aw >> 1) - (al >> 1);
      i4 = aw / 100;
      i1 = (n = aj + i4) + a[ad][0].getWidth() + i4;
      for (i4 = ag; i4 < ag + af; i4++) {
        Hashtable hashtable = a[ad][i4];
        a(graphics, (Image)a[ad][hashtable], n, m, 6);
        if (ad == 2 || hashtable == (b[ad]).length - 1)
          R = 2; 
        a(a(b[ad][hashtable]), graphics, i1, m, 6);
        m += i2;
      } 
      ai = ah - ag;
      ak = i3 + i2 * ai;
      am = i2;
      aF = i3;
      graphics.setColor(16545540);
      graphics.drawRect(aj, ak, al, am);
    } else if (Z == p) {
      int m = aw / 2;
      j = (ax << 3) / 100;
      a(paramGraphics, c[p], m, j, 17);
      a = true;
      a(q, (Graphics)null, 0, 0, 0);
      c[Z].getHeight();
      if (a[0] != null)
        R = 0; 
      a(a(r), paramGraphics, aw - (b[4].getWidth() + 8 << 1), aw / 2, ax * 60 / 100, 3);
    } else if (Z == l) {
      boolean bool = (ax >= 128) ? true : false;
      j = (h != null && h.length() > 0) ? 1 : 0;
      k = bool ? b[10].getHeight() : 0;
      int m = e + k * 3 / 5;
      if (c[l].getWidth() > 220) {
        paramGraphics.setColor(13421772);
        paramGraphics.fillRect(ay + 20, m, 3, 54);
        m += 54;
      } else if (c[l].getWidth() > 140) {
        paramGraphics.setColor(14145495);
        paramGraphics.fillRect(ay + 14, m, 2, 37);
        m += 37;
      } else if (c[l].getWidth() > 100) {
        paramGraphics.setColor(14465464);
        paramGraphics.fillRect(ay + 11, m, 1, 26);
        m += 26;
      } 
      m += c[l].getHeight();
      a(paramGraphics, c[l], ay, m, 33);
      a(paramGraphics, (Image)a, ay + (c[l].getWidth() >> 1) + 1, m, 40);
      aD = c[l].getWidth();
      aE = c[l].getHeight();
      aB = ay - 1 - aD / 2;
      aC = m - c[l].getHeight();
      if (bool)
        a(paramGraphics, b[10], ay, e, 17); 
      if (j != 0) {
        R = 2;
        int n = au - m;
        byte b = 3;
        if (M << 1 > n) {
          m += M / 3;
          b = 17;
        } else {
          m += n / 2;
        } 
        a(h, paramGraphics, aw, ay, m, b);
      } 
    } else if (Z == o) {
      boolean bool = (ax >= 128) ? true : false;
      j = c[Z].getWidth() * 70 / 100;
      k = c[Z].getHeight() >> 1;
      int m = (aw >> 1) - (j >> 1);
      int n = (ax >> 1) - (k >> 1);
      int i1 = j;
      int i2 = k;
      i2 = 0;
      m = 15812117;
      k = 16437549;
      i1 = i2;
      n = i1;
      m = n;
      k = m;
      Graphics graphics = paramGraphics;
      if (m + i1 > ax)
        i1 = ax - m; 
      if (k + n > aw)
        n = aw - k; 
      for (i2 = m; i2 < m + i1; i2++) {
        int i3 = 250 + (i2 - m) * -9 / i1;
        int i4 = 209 + (i2 - m) * -139 / i1;
        int i5 = 45 + (i2 - m) * -24 / i1;
        graphics.setColor(i3, i4, i5);
        graphics.drawLine(k, i2, k + n, i2);
      } 
      n = ax / 2;
      a(paramGraphics, c[Z], ay, n, 3);
      aD = (aD = c[Z].getWidth()) - 2 * b[5].getWidth();
      aE = c[Z].getHeight();
      aB = ay - aD / 2;
      aC = n - aE / 2;
      if (bool)
        a(paramGraphics, b[10], ay, e, 17); 
      if (b == null) {
        a = true;
        a(a(ap), null, 0, 0, 0, 0);
        n -= S / 2;
        int i3 = R;
        R = 0;
        a(a(ap), paramGraphics, c[Z].getWidth() / 2, ay, n, 17);
        R = i3;
      } else {
        a(paramGraphics, (Image)b, ay, ax / 2, 3);
      } 
    } else {
      a = true;
      a(a(ap), paramGraphics, 0, 0, 0, 0);
      int m = c[Z].getHeight();
      j = 0;
      k = 0;
      boolean bool = false;
      int n = (n = aw - 4) - (b[12].getWidth() << 1);
      if (T > n)
        j = b[12].getHeight(); 
      int i1 = m + S + j;
      int i2 = Math.max(0, ax - i1);
      n = (aw <= 176) ? 2 : 0;
      if (S > (M << 1) + n && i2 / 3 > (M + n) / 2) {
        i1 = m + (M << 1) + j;
        i2 = Math.max(0, ax - i1);
        bool = true;
      } 
      int i3 = i2 / 3;
      if (j > 0) {
        j = ax - b[12].getHeight();
        i1 = m + S;
        i2 = Math.max(0, ax - i1);
        if (S > (M << 1) + n && i2 / 3 > S - (M + n << 1)) {
          i1 = m + (M << 1);
          i2 = Math.max(0, ax - i1);
          bool = true;
        } 
        m = i2 / 3;
        if ((n = m * 2 + S + c[Z].getHeight()) < j)
          i3 = m; 
      } 
      m = j = i3;
      a(paramGraphics, c[Z], ay, m, 17);
      aD = (aD = c[Z].getWidth()) - 2 * b[5].getWidth();
      aE = c[Z].getHeight();
      aB = ay - aD / 2;
      aC = m;
      j += i3 + c[Z].getHeight();
      if (a[0] != null)
        R = 0; 
      if (bool)
        k = -(M / 2); 
      a(a(ap), paramGraphics, 0, ay, j + k, 17);
    } 
    d(paramGraphics);
    if (an > 1) {
      int m = Math.abs((int)(System.currentTimeMillis() / 80L % 8L) - 4);
      j = 5;
      k = 7;
      if (d != null || aA == 23) {
        j = 4;
        W++;
      } 
      if (e != null || aA == 24) {
        k = 6;
        W++;
      } 
      int n = m + 1 + b[j].getWidth();
      b[j].getWidth();
      a(paramGraphics, b[j], n, az, 10);
      a(paramGraphics, b[k], aw - n, az, 6);
      if (W > 4) {
        d = false;
        e = false;
        W = 0;
      } 
    } 
  }
  
  private static void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, boolean paramBoolean1, boolean paramBoolean2) {
    paramBoolean1 = paramBoolean2 ? true : true;
    if (paramInt3 % 2 == 0)
      paramInt3--; 
    paramGraphics.setColor(46319);
    a(paramGraphics, paramInt1, paramInt2, paramInt1 - (paramInt3 >> 1), paramInt2 + paramBoolean1 * (paramInt3 >> 1), paramInt1 + (paramInt3 >> 1), paramInt2 + paramBoolean1 * (paramInt3 >> 1));
    paramGraphics.setColor(paramInt4);
    a(paramGraphics, paramInt1, paramInt2 + paramBoolean1, paramInt1 - (paramInt3 >> 1) + 2, paramInt2 + paramBoolean1 * (paramInt3 >> 1) - paramBoolean1, paramInt1 + (paramInt3 >> 1) - 2, paramInt2 + paramBoolean1 * (paramInt3 >> 1) - paramBoolean1);
  }
  
  private static void c(Graphics paramGraphics) {
    if (j != null) {
      paramGraphics.setColor(b);
      if (a[0] != null)
        paramGraphics.setColor(16744192); 
      if (!m && aA == 27) {
        paramGraphics.setColor(14588928);
        paramGraphics.drawRect(at - 2, au - 2, ar + 3, as + 4);
        paramGraphics.drawRect(at - 1, au - 1, ar + 1, as + 2);
        paramGraphics.setColor(5767410);
      } 
      R = 0;
      paramGraphics.fillRect(at, au, ar, as + 1);
      a(aq, paramGraphics, ay, au + (as >> 1), 3);
    } 
  }
  
  private static void d(Graphics paramGraphics) {
    // Byte code:
    //   0: getstatic i.ax : I
    //   3: iconst_2
    //   4: isub
    //   5: istore_1
    //   6: getstatic i.c : I
    //   9: istore_2
    //   10: getstatic i.aw : I
    //   13: getstatic i.d : I
    //   16: isub
    //   17: istore_3
    //   18: getstatic i.f : Z
    //   21: ifeq -> 25
    //   24: return
    //   25: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   28: bipush #12
    //   30: aaload
    //   31: astore #4
    //   33: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   36: bipush #12
    //   38: aaload
    //   39: astore #5
    //   41: getstatic i.aA : I
    //   44: bipush #26
    //   46: if_icmpne -> 60
    //   49: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   52: bipush #13
    //   54: aaload
    //   55: astore #5
    //   57: goto -> 82
    //   60: getstatic i.aA : I
    //   63: bipush #25
    //   65: if_icmpne -> 82
    //   68: getstatic i.m : Z
    //   71: ifeq -> 82
    //   74: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   77: bipush #13
    //   79: aaload
    //   80: astore #4
    //   82: getstatic i.b : B
    //   85: iconst_1
    //   86: ior
    //   87: i2b
    //   88: putstatic i.b : B
    //   91: getstatic i.a : B
    //   94: iconst_1
    //   95: ior
    //   96: i2b
    //   97: putstatic i.a : B
    //   100: getstatic i.b : B
    //   103: iconst_2
    //   104: ior
    //   105: i2b
    //   106: putstatic i.b : B
    //   109: getstatic i.a : B
    //   112: iconst_2
    //   113: ior
    //   114: i2b
    //   115: putstatic i.a : B
    //   118: getstatic i.b : B
    //   121: iconst_1
    //   122: iand
    //   123: ifeq -> 136
    //   126: aload_0
    //   127: aload #4
    //   129: iload_2
    //   130: iload_1
    //   131: bipush #36
    //   133: invokestatic a : (Ljavax/microedition/lcdui/Graphics;Ljavax/microedition/lcdui/Image;III)V
    //   136: getstatic i.b : B
    //   139: iconst_2
    //   140: iand
    //   141: ifeq -> 154
    //   144: aload_0
    //   145: aload #5
    //   147: iload_3
    //   148: iload_1
    //   149: bipush #40
    //   151: invokestatic a : (Ljavax/microedition/lcdui/Graphics;Ljavax/microedition/lcdui/Image;III)V
    //   154: iload_2
    //   155: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   158: bipush #12
    //   160: aaload
    //   161: invokevirtual getWidth : ()I
    //   164: iconst_2
    //   165: idiv
    //   166: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   169: bipush #9
    //   171: aaload
    //   172: invokevirtual getWidth : ()I
    //   175: iconst_2
    //   176: idiv
    //   177: isub
    //   178: iadd
    //   179: istore_2
    //   180: iload_3
    //   181: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   184: bipush #12
    //   186: aaload
    //   187: invokevirtual getWidth : ()I
    //   190: ineg
    //   191: iconst_2
    //   192: idiv
    //   193: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   196: bipush #8
    //   198: aaload
    //   199: invokevirtual getWidth : ()I
    //   202: iconst_2
    //   203: idiv
    //   204: iadd
    //   205: iadd
    //   206: istore_3
    //   207: iload_1
    //   208: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   211: bipush #12
    //   213: aaload
    //   214: invokevirtual getHeight : ()I
    //   217: ineg
    //   218: iconst_2
    //   219: idiv
    //   220: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   223: bipush #9
    //   225: aaload
    //   226: invokevirtual getHeight : ()I
    //   229: iconst_2
    //   230: idiv
    //   231: iadd
    //   232: iadd
    //   233: istore_1
    //   234: getstatic i.a : B
    //   237: iconst_1
    //   238: ior
    //   239: i2b
    //   240: dup
    //   241: putstatic i.a : B
    //   244: iconst_2
    //   245: ior
    //   246: i2b
    //   247: dup
    //   248: putstatic i.a : B
    //   251: iconst_1
    //   252: iand
    //   253: ifeq -> 270
    //   256: aload_0
    //   257: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   260: bipush #9
    //   262: aaload
    //   263: iload_2
    //   264: iload_1
    //   265: bipush #36
    //   267: invokestatic a : (Ljavax/microedition/lcdui/Graphics;Ljavax/microedition/lcdui/Image;III)V
    //   270: getstatic i.a : B
    //   273: iconst_2
    //   274: iand
    //   275: ifeq -> 292
    //   278: aload_0
    //   279: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   282: bipush #8
    //   284: aaload
    //   285: iload_3
    //   286: iload_1
    //   287: bipush #40
    //   289: invokestatic a : (Ljavax/microedition/lcdui/Graphics;Ljavax/microedition/lcdui/Image;III)V
    //   292: return
  }
  
  private static Image a(byte[] paramArrayOfbyte, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    paramInt1 = 0;
    for (paramInt3 = 2; paramInt1 == 0 && paramInt3 < paramInt2 + 2; paramInt3++) {
      if ((paramArrayOfbyte[paramInt3] & 0xFF) == 80 && (paramArrayOfbyte[paramInt3 + 1] & 0xFF) == 76 && (paramArrayOfbyte[paramInt3 + 2] & 0xFF) == 84 && (paramArrayOfbyte[paramInt3 + 3] & 0xFF) == 69)
        paramInt1 = paramInt3; 
    } 
    paramInt3 = (paramArrayOfbyte[paramInt1 - 4] << 24 & 0xFF000000) + (paramArrayOfbyte[paramInt1 - 3] << 16 & 0xFF0000) + (paramArrayOfbyte[paramInt1 - 2] << 8 & 0xFF00) + (paramArrayOfbyte[paramInt1 - 1] & 0xFF);
    paramArrayOfbyte[paramInt1 + 4 + 3] = (byte)(paramInt4 >> 16 & 0xFF);
    paramArrayOfbyte[paramInt1 + 4 + 3 + 1] = (byte)(paramInt4 >> 8 & 0xFF);
    paramArrayOfbyte[paramInt1 + 4 + 3 + 2] = (byte)paramInt4;
    byte[] arrayOfByte = new byte[paramInt3 + 4];
    System.arraycopy(paramArrayOfbyte, paramInt1, arrayOfByte, 0, paramInt3 + 4);
    long[] arrayOfLong = new long[256];
    byte b;
    for (b = 0; b < 'Ā'; b++) {
      long l1 = b;
      for (byte b1 = 0; b1 < 8; b1++) {
        if ((l1 & 0x1L) == 1L) {
          l1 = 0xEDB88320L ^ l1 >> 1L;
        } else {
          l1 >>= 1L;
        } 
      } 
      arrayOfLong[b] = l1;
    } 
    long l = 4294967295L;
    for (b = 0; b < arrayOfByte.length; b++)
      l = arrayOfLong[(int)(l ^ arrayOfByte[b]) & 0xFF] ^ l >> 8L; 
    l ^= 0xFFFFFFFFL;
    paramArrayOfbyte[paramInt1 + 4 + paramInt3] = (byte)(int)((l & 0xFFFFFFFFFF000000L) >> 24L);
    paramArrayOfbyte[paramInt1 + 4 + paramInt3 + 1] = (byte)(int)((l & 0xFF0000L) >> 16L);
    paramArrayOfbyte[paramInt1 + 4 + paramInt3 + 2] = (byte)(int)((l & 0xFF00L) >> 8L);
    paramArrayOfbyte[paramInt1 + 4 + paramInt3 + 3] = (byte)(int)(l & 0xFFL);
    System.gc();
    paramInt2 = paramInt2;
    paramInt1 = 2;
    return Image.createImage(paramArrayOfbyte = paramArrayOfbyte, paramInt1, paramInt2);
  }
  
  private static void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    if (paramInt3 > paramInt4)
      paramInt3 = paramInt4; 
    int j = (aw - paramInt2) / 2;
    paramGraphics.setClip(j, 0, paramInt2 + 2, ax);
    paramGraphics.setColor(16777215);
    paramGraphics.drawRect(j, paramInt1, paramInt2, 6);
    paramInt2 = (paramInt2 - 2 - 2) * paramInt3 / paramInt4 + 1;
    paramGraphics.setColor(16711680);
    paramGraphics.fillRect(j + 1 + 1, paramInt1 + 1 + 1, paramInt2, 3);
  }
  
  private static void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6) {
    paramGraphics.fillTriangle(paramInt1, paramInt2, paramInt3, paramInt4, paramInt5, paramInt6);
  }
  
  private static void a(Graphics paramGraphics, Image paramImage, int paramInt1, int paramInt2, int paramInt3) {
    paramGraphics.drawImage(paramImage, paramInt1, paramInt2, paramInt3);
  }
  
  private static void b(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    paramInt1 = Math.max(paramInt1, 0);
    paramInt2 = Math.max(paramInt2, 0);
    paramInt3 = Math.min(paramInt3, aw);
    paramInt4 = Math.min(paramInt4, ax);
    paramGraphics.setClip(paramInt1, paramInt2, paramInt3, paramInt4);
  }
  
  public final void run() {
    while (g != null) {
      try {
        if (g != null) {
          if ((d = (int[])g) != null && d.length() > 0) {
            int[] arrayOfInt = d;
            d = null;
            (new StringBuffer()).append("urlPlatformRequest = ").append((String)this);
            try {
              arrayOfInt = this;
              a.platformRequest((String)this);
              Thread.sleep(200L);
            } catch (Exception exception) {}
            X = 1;
            a.notifyDestroyed();
          } 
          g = null;
        } 
        Thread.sleep(1000L);
      } catch (Exception exception) {}
    } 
  }
  
  public final void commandAction(Command paramCommand, Displayable paramDisplayable) {
    if (f != null) {
      if (paramCommand == a) {
        a(25);
        return;
      } 
      if (paramCommand == b)
        a(26); 
    } 
  }
  
  private static InputStream a(String paramString) {
    return "a".getClass().getResourceAsStream(paramString);
  }
  
  private static void f() {
    // Byte code:
    //   0: iconst_0
    //   1: istore_0
    //   2: getstatic i.aw : I
    //   5: iconst_2
    //   6: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   9: iconst_5
    //   10: aaload
    //   11: invokevirtual getWidth : ()I
    //   14: imul
    //   15: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   18: iconst_5
    //   19: aaload
    //   20: invokevirtual getWidth : ()I
    //   23: iconst_4
    //   24: idiv
    //   25: iadd
    //   26: isub
    //   27: istore_0
    //   28: getstatic i.aw : I
    //   31: getstatic i.ax : I
    //   34: if_icmple -> 50
    //   37: iload_0
    //   38: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   41: iconst_5
    //   42: aaload
    //   43: invokevirtual getWidth : ()I
    //   46: iconst_2
    //   47: idiv
    //   48: isub
    //   49: istore_0
    //   50: getstatic i.aw : I
    //   53: iconst_1
    //   54: ishr
    //   55: iload_0
    //   56: iconst_1
    //   57: ishr
    //   58: isub
    //   59: istore_1
    //   60: getstatic i.aw : I
    //   63: bipush #100
    //   65: idiv
    //   66: istore_2
    //   67: iload_1
    //   68: iload_2
    //   69: iadd
    //   70: dup
    //   71: istore_3
    //   72: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   75: bipush #11
    //   77: aaload
    //   78: invokevirtual getWidth : ()I
    //   81: iadd
    //   82: iload_2
    //   83: iadd
    //   84: istore_2
    //   85: iload_1
    //   86: iload_0
    //   87: iadd
    //   88: iload_2
    //   89: isub
    //   90: istore_0
    //   91: iconst_0
    //   92: istore_1
    //   93: iload_1
    //   94: getstatic i.f : [Ljava/lang/String;
    //   97: arraylength
    //   98: if_icmpge -> 867
    //   101: getstatic i.f : [Ljava/lang/String;
    //   104: iload_1
    //   105: aaload
    //   106: ifnull -> 118
    //   109: iload_1
    //   110: getstatic i.q : I
    //   113: iconst_1
    //   114: isub
    //   115: if_icmpeq -> 861
    //   118: getstatic i.f : [Ljava/lang/String;
    //   121: iload_1
    //   122: aaload
    //   123: ifnull -> 861
    //   126: iload_1
    //   127: getstatic i.s : I
    //   130: if_icmpeq -> 180
    //   133: iload_1
    //   134: getstatic i.u : I
    //   137: if_icmpeq -> 180
    //   140: iload_1
    //   141: getstatic i.y : I
    //   144: if_icmpeq -> 180
    //   147: iload_1
    //   148: getstatic i.r : I
    //   151: if_icmpeq -> 180
    //   154: iload_1
    //   155: getstatic i.q : I
    //   158: if_icmplt -> 180
    //   161: iload_1
    //   162: getstatic i.D : I
    //   165: if_icmplt -> 861
    //   168: iload_1
    //   169: getstatic i.F : I
    //   172: getstatic i.d : [Ljava/lang/String;
    //   175: arraylength
    //   176: iadd
    //   177: if_icmpge -> 861
    //   180: getstatic i.aw : I
    //   183: istore_2
    //   184: iload_1
    //   185: getstatic i.r : I
    //   188: if_icmpne -> 195
    //   191: iconst_4
    //   192: goto -> 196
    //   195: iconst_3
    //   196: istore_3
    //   197: getstatic i.c : [Ljava/lang/String;
    //   200: arraylength
    //   201: iconst_1
    //   202: if_icmple -> 224
    //   205: iload_1
    //   206: getstatic i.D : I
    //   209: if_icmplt -> 224
    //   212: iload_1
    //   213: getstatic i.D : I
    //   216: getstatic i.c : [Ljava/lang/String;
    //   219: arraylength
    //   220: iadd
    //   221: if_icmplt -> 258
    //   224: getstatic i.d : [Ljava/lang/String;
    //   227: arraylength
    //   228: iconst_1
    //   229: if_icmple -> 251
    //   232: iload_1
    //   233: getstatic i.F : I
    //   236: if_icmplt -> 251
    //   239: iload_1
    //   240: getstatic i.F : I
    //   243: getstatic i.d : [Ljava/lang/String;
    //   246: arraylength
    //   247: iadd
    //   248: if_icmplt -> 258
    //   251: iload_1
    //   252: getstatic i.r : I
    //   255: if_icmpne -> 262
    //   258: iload_0
    //   259: goto -> 344
    //   262: iload_1
    //   263: getstatic i.s : I
    //   266: if_icmpeq -> 283
    //   269: iload_1
    //   270: getstatic i.u : I
    //   273: if_icmpeq -> 283
    //   276: iload_1
    //   277: getstatic i.y : I
    //   280: if_icmpne -> 307
    //   283: iconst_2
    //   284: istore_3
    //   285: getstatic i.aw : I
    //   288: getstatic i.b : [Ljavax/microedition/lcdui/Image;
    //   291: bipush #12
    //   293: aaload
    //   294: invokevirtual getWidth : ()I
    //   297: iconst_1
    //   298: ishl
    //   299: isub
    //   300: dup
    //   301: istore_2
    //   302: iconst_4
    //   303: isub
    //   304: goto -> 344
    //   307: iload_1
    //   308: getstatic i.q : I
    //   311: iconst_1
    //   312: isub
    //   313: if_icmpne -> 345
    //   316: getstatic i.c : [Ljavax/microedition/lcdui/Image;
    //   319: getstatic i.o : I
    //   322: aaload
    //   323: ifnull -> 341
    //   326: getstatic i.c : [Ljavax/microedition/lcdui/Image;
    //   329: getstatic i.o : I
    //   332: aaload
    //   333: invokevirtual getWidth : ()I
    //   336: iconst_1
    //   337: ishr
    //   338: goto -> 344
    //   341: getstatic i.aw : I
    //   344: istore_2
    //   345: getstatic i.f : [Ljava/lang/String;
    //   348: iload_1
    //   349: getstatic i.f : [Ljava/lang/String;
    //   352: iload_1
    //   353: aaload
    //   354: iload_2
    //   355: iload_3
    //   356: iconst_1
    //   357: istore_2
    //   358: istore #4
    //   360: istore_3
    //   361: astore_2
    //   362: ldc ''
    //   364: astore #5
    //   366: iconst_0
    //   367: istore #6
    //   369: iconst_0
    //   370: istore #7
    //   372: aload_2
    //   373: astore_2
    //   374: ldc ''
    //   376: astore #8
    //   378: aload_2
    //   379: invokevirtual toCharArray : ()[C
    //   382: astore #9
    //   384: iconst_0
    //   385: istore #10
    //   387: iload #10
    //   389: aload_2
    //   390: invokevirtual length : ()I
    //   393: if_icmpge -> 597
    //   396: aload #9
    //   398: iload #10
    //   400: caload
    //   401: ldc 65292
    //   403: if_icmpeq -> 446
    //   406: aload #9
    //   408: iload #10
    //   410: caload
    //   411: ldc 65281
    //   413: if_icmpeq -> 446
    //   416: aload #9
    //   418: iload #10
    //   420: caload
    //   421: ldc 65311
    //   423: if_icmpeq -> 446
    //   426: aload #9
    //   428: iload #10
    //   430: caload
    //   431: ldc 65307
    //   433: if_icmpeq -> 446
    //   436: aload #9
    //   438: iload #10
    //   440: caload
    //   441: ldc 65306
    //   443: if_icmpne -> 496
    //   446: new java/lang/StringBuffer
    //   449: dup
    //   450: invokespecial <init> : ()V
    //   453: aload #8
    //   455: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   458: aload #9
    //   460: iload #10
    //   462: caload
    //   463: invokevirtual append : (C)Ljava/lang/StringBuffer;
    //   466: invokevirtual toString : ()Ljava/lang/String;
    //   469: astore #8
    //   471: new java/lang/StringBuffer
    //   474: dup
    //   475: invokespecial <init> : ()V
    //   478: aload #8
    //   480: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   483: bipush #124
    //   485: invokevirtual append : (C)Ljava/lang/StringBuffer;
    //   488: invokevirtual toString : ()Ljava/lang/String;
    //   491: astore #8
    //   493: goto -> 591
    //   496: aload #9
    //   498: iload #10
    //   500: caload
    //   501: bipush #8
    //   503: if_icmpne -> 531
    //   506: new java/lang/StringBuffer
    //   509: dup
    //   510: invokespecial <init> : ()V
    //   513: aload #8
    //   515: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   518: bipush #124
    //   520: invokevirtual append : (C)Ljava/lang/StringBuffer;
    //   523: invokevirtual toString : ()Ljava/lang/String;
    //   526: astore #8
    //   528: goto -> 591
    //   531: aload #9
    //   533: iload #10
    //   535: caload
    //   536: bipush #10
    //   538: if_icmpne -> 566
    //   541: new java/lang/StringBuffer
    //   544: dup
    //   545: invokespecial <init> : ()V
    //   548: aload #8
    //   550: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   553: bipush #32
    //   555: invokevirtual append : (C)Ljava/lang/StringBuffer;
    //   558: invokevirtual toString : ()Ljava/lang/String;
    //   561: astore #8
    //   563: goto -> 591
    //   566: new java/lang/StringBuffer
    //   569: dup
    //   570: invokespecial <init> : ()V
    //   573: aload #8
    //   575: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   578: aload #9
    //   580: iload #10
    //   582: caload
    //   583: invokevirtual append : (C)Ljava/lang/StringBuffer;
    //   586: invokevirtual toString : ()Ljava/lang/String;
    //   589: astore #8
    //   591: iinc #10, 1
    //   594: goto -> 387
    //   597: getstatic i.b : [Ljava/lang/String;
    //   600: getstatic i.av : I
    //   603: aaload
    //   604: ldc 'ZH-TW'
    //   606: invokevirtual equals : (Ljava/lang/Object;)Z
    //   609: ifeq -> 696
    //   612: aload #8
    //   614: bipush #124
    //   616: invokevirtual indexOf : (I)I
    //   619: iconst_m1
    //   620: if_icmpne -> 696
    //   623: aload #8
    //   625: bipush #32
    //   627: invokevirtual indexOf : (I)I
    //   630: iconst_m1
    //   631: if_icmpne -> 696
    //   634: aload #8
    //   636: invokevirtual length : ()I
    //   639: iconst_5
    //   640: if_icmple -> 696
    //   643: new java/lang/StringBuffer
    //   646: dup
    //   647: invokespecial <init> : ()V
    //   650: aload #8
    //   652: iconst_0
    //   653: aload #8
    //   655: invokevirtual length : ()I
    //   658: iconst_1
    //   659: ishr
    //   660: invokevirtual substring : (II)Ljava/lang/String;
    //   663: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   666: ldc '|'
    //   668: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   671: aload #8
    //   673: aload #8
    //   675: invokevirtual length : ()I
    //   678: iconst_1
    //   679: ishr
    //   680: aload #8
    //   682: invokevirtual length : ()I
    //   685: invokevirtual substring : (II)Ljava/lang/String;
    //   688: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   691: invokevirtual toString : ()Ljava/lang/String;
    //   694: astore #8
    //   696: aload #8
    //   698: dup
    //   699: astore_2
    //   700: iload_3
    //   701: iconst_1
    //   702: invokestatic a : (Ljava/lang/String;IZ)[S
    //   705: astore_3
    //   706: aload_2
    //   707: invokevirtual toCharArray : ()[C
    //   710: astore #8
    //   712: iconst_0
    //   713: istore #9
    //   715: iload #9
    //   717: aload_3
    //   718: iconst_0
    //   719: saload
    //   720: if_icmpge -> 845
    //   723: iload #6
    //   725: ifeq -> 767
    //   728: iinc #7, 1
    //   731: aload #5
    //   733: invokevirtual trim : ()Ljava/lang/String;
    //   736: astore #5
    //   738: iload #7
    //   740: iload #4
    //   742: if_icmpge -> 845
    //   745: new java/lang/StringBuffer
    //   748: dup
    //   749: invokespecial <init> : ()V
    //   752: aload #5
    //   754: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   757: ldc '\\n'
    //   759: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   762: invokevirtual toString : ()Ljava/lang/String;
    //   765: astore #5
    //   767: new java/lang/StringBuffer
    //   770: dup
    //   771: invokespecial <init> : ()V
    //   774: aload #5
    //   776: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   779: aload_2
    //   780: iload #6
    //   782: aload_3
    //   783: iload #9
    //   785: iconst_1
    //   786: ishl
    //   787: iconst_1
    //   788: iadd
    //   789: saload
    //   790: invokevirtual substring : (II)Ljava/lang/String;
    //   793: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   796: invokevirtual toString : ()Ljava/lang/String;
    //   799: astore #5
    //   801: aload_3
    //   802: iload #9
    //   804: iconst_1
    //   805: ishl
    //   806: iconst_1
    //   807: iadd
    //   808: saload
    //   809: istore #6
    //   811: aload_2
    //   812: invokevirtual length : ()I
    //   815: iload #6
    //   817: if_icmpeq -> 839
    //   820: aload #8
    //   822: aload_3
    //   823: iload #9
    //   825: iconst_1
    //   826: ishl
    //   827: iconst_1
    //   828: iadd
    //   829: saload
    //   830: caload
    //   831: bipush #10
    //   833: if_icmpne -> 839
    //   836: iinc #6, 1
    //   839: iinc #9, 1
    //   842: goto -> 715
    //   845: aload #5
    //   847: aastore
    //   848: getstatic i.f : [Ljava/lang/String;
    //   851: iload_1
    //   852: getstatic i.f : [Ljava/lang/String;
    //   855: iload_1
    //   856: aaload
    //   857: invokestatic a : (Ljava/lang/String;)Ljava/lang/String;
    //   860: aastore
    //   861: iinc #1, 1
    //   864: goto -> 93
    //   867: return
    //   868: pop
    //   869: return
    // Exception table:
    //   from	to	target	type
    //   91	867	868	java/lang/Exception
  }
  
  private static short[] a(String paramString, int paramInt, boolean paramBoolean) {
    int j = paramString.length();
    short s1 = 0;
    short s2 = 1;
    int k = 0;
    int m = 0;
    boolean bool = false;
    short s3 = 0;
    char[] arrayOfChar = paramString.toCharArray();
    for (int n = 0; n < j; n++) {
      if ((m = arrayOfChar[n]) == ' ') {
        s1 = (short)(s1 + a(m, P));
        m = k;
        k = (short)n;
        bool = true;
        s3 = 0;
        if (k == j - 2 && s1 + a(arrayOfChar[k + 1], P) > paramInt) {
          k = m;
          s2 = (short)(s2 + 1);
          b[s2] = (short)(k + 1);
          s2 = (short)(s2 + 1);
          b[s2] = (short)s1;
          s1 = 0;
        } 
        if (s1 > paramInt) {
          bool = false;
          int i1 = k;
          while (i1 >= 0 && arrayOfChar[i1] == ' ') {
            i1--;
            s1 = (short)(s1 - a(32, P));
          } 
          for (i1 = 0; k < j && arrayOfChar[k] == ' '; i1++)
            k = (short)(k + 1); 
          if (i1 == 1 && n == j - 2) {
            k = m;
          } else {
            n = k = (short)(k - 1);
          } 
          s2 = (short)(s2 + 1);
          b[s2] = (short)(k + 1);
          s2 = (short)(s2 + 1);
          b[s2] = (short)s1;
          s1 = 0;
        } 
      } else if (m == 124) {
        if (paramBoolean) {
          s1 = (short)(s1 + a(m, P));
          k = (short)n;
          bool = true;
          s3 = 0;
          if (s1 > paramInt) {
            bool = false;
            int i1 = k;
            while (i1 >= 0 && arrayOfChar[i1] == ' ') {
              i1--;
              s1 = (short)(s1 - a(32, P));
            } 
            while (k < j && arrayOfChar[k] == ' ')
              k = (short)(k + 1); 
            n = k = (short)(k - 1);
            s2 = (short)(s2 + 1);
            b[s2] = (short)(k + 1);
            s2 = (short)(s2 + 1);
            b[s2] = (short)s1;
            s1 = 0;
          } 
        } else {
          break;
        } 
      } else if (m == 10) {
        s2 = (short)(s2 + 1);
        b[s2] = (short)n;
        s2 = (short)(s2 + 1);
        b[s2] = s1;
        s1 = 0;
        s3 = 0;
      } else {
        int i1 = a(m, P) + h;
        s3 = (short)(s3 + i1);
        if ((s1 = (short)(s1 + i1)) > paramInt && bool) {
          bool = false;
          i1 = k;
          while (i1 >= 0 && arrayOfChar[i1] == ' ') {
            i1--;
            s1 = (short)(s1 - a(32, Q));
          } 
          s2 = (short)(s2 + 1);
          b[s2] = (short)(k + 1);
          s2 = (short)(s2 + 1);
          b[s2] = (short)(s1 - s3);
          s1 = 0;
          n = k;
        } 
      } 
    } 
    if (s1 != 0) {
      s2 = (short)(s2 + 1);
      b[s2] = (short)j;
      s2 = (short)(s2 + 1);
      b[s2] = s1;
    } 
    b[0] = (short)(s2 / 2);
    return b;
  }
  
  private static String a(String paramString) {
    String str = "";
    char[] arrayOfChar = paramString.toCharArray();
    for (byte b = 0; b < paramString.length(); b++) {
      if (arrayOfChar[b] != '|')
        str = str + arrayOfChar[b]; 
    } 
    return str;
  }
}


/* Location:              /home/takurukagami/Downloads/ZombieInfection2_LG_GT500_EN_IGP_ATT_MRC_TS_128_GT505.jar!/i.class
 * Java compiler version: 1 (45.3)
 * JD-Core Version:       1.1.3
 */