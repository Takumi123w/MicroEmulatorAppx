import java.io.InputStream;
import java.io.OutputStream;
import javax.microedition.io.HttpConnection;

public final class l implements Runnable {
  private final int a;
  
  private Thread a;
  
  private String d;
  
  private HttpConnection a;
  
  private InputStream a;
  
  private OutputStream a;
  
  public String a;
  
  private boolean b;
  
  public boolean a = true;
  
  public static String b = "GameloftClient/1.0";
  
  public static String c = null;
  
  public l() {
    this.a = null;
    this.a = null;
    this.a = null;
    this.a = null;
    this.b = Character.MIN_VALUE;
    this.a = false;
  }
  
  public boolean a() {
    return this.b;
  }
  
  public void a() {
    // Byte code:
    //   0: aload_0
    //   1: getfield a : Ljavax/microedition/io/HttpConnection;
    //   4: ifnull -> 65
    //   7: aload_0
    //   8: getfield a : Ljavax/microedition/io/HttpConnection;
    //   11: dup
    //   12: astore_1
    //   13: monitorenter
    //   14: aload_0
    //   15: getfield a : Ljava/io/InputStream;
    //   18: invokevirtual close : ()V
    //   21: aload_1
    //   22: monitorexit
    //   23: goto -> 31
    //   26: astore_2
    //   27: aload_1
    //   28: monitorexit
    //   29: aload_2
    //   30: athrow
    //   31: goto -> 35
    //   34: astore_1
    //   35: aload_0
    //   36: getfield a : Ljavax/microedition/io/HttpConnection;
    //   39: dup
    //   40: astore_1
    //   41: monitorenter
    //   42: aload_0
    //   43: getfield a : Ljavax/microedition/io/HttpConnection;
    //   46: invokeinterface close : ()V
    //   51: aload_1
    //   52: monitorexit
    //   53: goto -> 61
    //   56: astore_3
    //   57: aload_1
    //   58: monitorexit
    //   59: aload_3
    //   60: athrow
    //   61: goto -> 65
    //   64: astore_1
    //   65: aload_0
    //   66: aconst_null
    //   67: putfield a : Ljava/io/InputStream;
    //   70: aload_0
    //   71: aconst_null
    //   72: putfield a : Ljavax/microedition/io/HttpConnection;
    //   75: aload_0
    //   76: aconst_null
    //   77: putfield a : Ljava/lang/Thread;
    //   80: invokestatic gc : ()V
    //   83: aload_0
    //   84: iconst_0
    //   85: putfield b : Z
    //   88: return
    // Exception table:
    //   from	to	target	type
    //   7	31	34	java/lang/Exception
    //   14	23	26	finally
    //   26	29	26	finally
    //   35	61	64	java/lang/Exception
    //   42	53	56	finally
    //   56	59	56	finally
  }
  
  public void b() {
    a();
    this.a = null;
  }
  
  public void a(String paramString1, String paramString2) {
    // Byte code:
    //   0: invokestatic gc : ()V
    //   3: aload_0
    //   4: getfield b : Z
    //   7: ifeq -> 59
    //   10: invokestatic currentTimeMillis : ()J
    //   13: getstatic j.a : J
    //   16: lsub
    //   17: getstatic j.a : I
    //   20: i2l
    //   21: lcmp
    //   22: ifle -> 29
    //   25: aload_0
    //   26: invokevirtual a : ()V
    //   29: aload_0
    //   30: dup
    //   31: astore_3
    //   32: monitorenter
    //   33: aload_0
    //   34: ldc2_w 50
    //   37: invokevirtual wait : (J)V
    //   40: aload_3
    //   41: monitorexit
    //   42: goto -> 52
    //   45: astore #4
    //   47: aload_3
    //   48: monitorexit
    //   49: aload #4
    //   51: athrow
    //   52: goto -> 3
    //   55: astore_3
    //   56: goto -> 3
    //   59: aload_0
    //   60: iconst_1
    //   61: putfield b : Z
    //   64: aload_0
    //   65: new java/lang/StringBuffer
    //   68: dup
    //   69: invokespecial <init> : ()V
    //   72: aload_1
    //   73: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   76: ldc '?b='
    //   78: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   81: aload_2
    //   82: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   85: invokevirtual toString : ()Ljava/lang/String;
    //   88: putfield d : Ljava/lang/String;
    //   91: new java/lang/StringBuffer
    //   94: dup
    //   95: invokespecial <init> : ()V
    //   98: aload_0
    //   99: dup_x1
    //   100: getfield d : Ljava/lang/String;
    //   103: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   106: ldc '&v=1'
    //   108: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   111: invokevirtual toString : ()Ljava/lang/String;
    //   114: putfield d : Ljava/lang/String;
    //   117: getstatic j.a : Ljava/lang/String;
    //   120: ldc 'TextHtml'
    //   122: invokevirtual equals : (Ljava/lang/Object;)Z
    //   125: ifne -> 150
    //   128: getstatic j.a : Ljava/lang/String;
    //   131: ldc 'texthtml'
    //   133: invokevirtual equals : (Ljava/lang/Object;)Z
    //   136: ifne -> 150
    //   139: getstatic j.a : Ljava/lang/String;
    //   142: ldc 'TEXTHTML'
    //   144: invokevirtual equals : (Ljava/lang/Object;)Z
    //   147: ifeq -> 179
    //   150: new java/lang/StringBuffer
    //   153: dup
    //   154: invokespecial <init> : ()V
    //   157: aload_0
    //   158: dup_x1
    //   159: getfield d : Ljava/lang/String;
    //   162: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   165: ldc '&texthtml=1'
    //   167: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   170: invokevirtual toString : ()Ljava/lang/String;
    //   173: putfield d : Ljava/lang/String;
    //   176: goto -> 238
    //   179: getstatic j.a : Ljava/lang/String;
    //   182: ldc 'TextPlain'
    //   184: invokevirtual equals : (Ljava/lang/Object;)Z
    //   187: ifne -> 212
    //   190: getstatic j.a : Ljava/lang/String;
    //   193: ldc 'textplain'
    //   195: invokevirtual equals : (Ljava/lang/Object;)Z
    //   198: ifne -> 212
    //   201: getstatic j.a : Ljava/lang/String;
    //   204: ldc 'TEXTPLAIN'
    //   206: invokevirtual equals : (Ljava/lang/Object;)Z
    //   209: ifeq -> 238
    //   212: new java/lang/StringBuffer
    //   215: dup
    //   216: invokespecial <init> : ()V
    //   219: aload_0
    //   220: dup_x1
    //   221: getfield d : Ljava/lang/String;
    //   224: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   227: ldc '&textplain=1'
    //   229: invokevirtual append : (Ljava/lang/String;)Ljava/lang/StringBuffer;
    //   232: invokevirtual toString : ()Ljava/lang/String;
    //   235: putfield d : Ljava/lang/String;
    //   238: aload_0
    //   239: getfield a : Ljava/lang/Thread;
    //   242: ifnull -> 256
    //   245: aload_0
    //   246: getfield a : Ljava/lang/Thread;
    //   249: invokevirtual join : ()V
    //   252: goto -> 256
    //   255: astore_3
    //   256: aload_0
    //   257: iconst_0
    //   258: putfield a : Z
    //   261: aload_0
    //   262: new java/lang/Thread
    //   265: dup
    //   266: aload_0
    //   267: invokespecial <init> : (Ljava/lang/Runnable;)V
    //   270: putfield a : Ljava/lang/Thread;
    //   273: aload_0
    //   274: getfield a : Ljava/lang/Thread;
    //   277: invokevirtual start : ()V
    //   280: return
    // Exception table:
    //   from	to	target	type
    //   10	52	55	java/lang/Exception
    //   33	42	45	finally
    //   45	49	45	finally
    //   245	252	255	java/lang/Exception
  }
  
  public void run() {
    // Byte code:
    //   0: aload_0
    //   1: iconst_0
    //   2: putfield a : Z
    //   5: aload_0
    //   6: aload_0
    //   7: getfield d : Ljava/lang/String;
    //   10: iconst_3
    //   11: invokestatic open : (Ljava/lang/String;I)Ljavax/microedition/io/Connection;
    //   14: checkcast javax/microedition/io/HttpConnection
    //   17: putfield a : Ljavax/microedition/io/HttpConnection;
    //   20: aload_0
    //   21: getfield a : Ljavax/microedition/io/HttpConnection;
    //   24: ldc 'GET'
    //   26: invokeinterface setRequestMethod : (Ljava/lang/String;)V
    //   31: aload_0
    //   32: getfield a : Ljavax/microedition/io/HttpConnection;
    //   35: ldc 'Connection'
    //   37: ldc 'close'
    //   39: invokeinterface setRequestProperty : (Ljava/lang/String;Ljava/lang/String;)V
    //   44: getstatic l.b : Ljava/lang/String;
    //   47: ifnull -> 64
    //   50: aload_0
    //   51: getfield a : Ljavax/microedition/io/HttpConnection;
    //   54: ldc 'User-Agent'
    //   56: getstatic l.b : Ljava/lang/String;
    //   59: invokeinterface setRequestProperty : (Ljava/lang/String;Ljava/lang/String;)V
    //   64: getstatic l.c : Ljava/lang/String;
    //   67: ifnull -> 84
    //   70: aload_0
    //   71: getfield a : Ljavax/microedition/io/HttpConnection;
    //   74: ldc 'CarrierDeviceId'
    //   76: getstatic l.c : Ljava/lang/String;
    //   79: invokeinterface setRequestProperty : (Ljava/lang/String;Ljava/lang/String;)V
    //   84: aload_0
    //   85: getfield a : Ljavax/microedition/io/HttpConnection;
    //   88: invokeinterface getResponseCode : ()I
    //   93: sipush #200
    //   96: if_icmpeq -> 120
    //   99: aload_0
    //   100: invokevirtual a : ()V
    //   103: aload_0
    //   104: iconst_1
    //   105: putfield a : Z
    //   108: aload_0
    //   109: iconst_0
    //   110: putfield b : Z
    //   113: getstatic GloftZOM2.a : LGloftZOM2;
    //   116: invokevirtual d : ()V
    //   119: return
    //   120: aload_0
    //   121: getfield a : Ljavax/microedition/io/HttpConnection;
    //   124: dup
    //   125: astore_1
    //   126: monitorenter
    //   127: aload_0
    //   128: aload_0
    //   129: getfield a : Ljavax/microedition/io/HttpConnection;
    //   132: invokeinterface openInputStream : ()Ljava/io/InputStream;
    //   137: putfield a : Ljava/io/InputStream;
    //   140: aload_1
    //   141: monitorexit
    //   142: goto -> 150
    //   145: astore_2
    //   146: aload_1
    //   147: monitorexit
    //   148: aload_2
    //   149: athrow
    //   150: invokestatic yield : ()V
    //   153: new java/io/ByteArrayOutputStream
    //   156: dup
    //   157: invokespecial <init> : ()V
    //   160: astore_1
    //   161: bipush #16
    //   163: newarray byte
    //   165: astore_2
    //   166: iconst_0
    //   167: istore_3
    //   168: iload_3
    //   169: iconst_m1
    //   170: if_icmpeq -> 254
    //   173: iconst_0
    //   174: istore #4
    //   176: iload #4
    //   178: bipush #16
    //   180: if_icmpge -> 194
    //   183: aload_2
    //   184: iload #4
    //   186: iconst_0
    //   187: bastore
    //   188: iinc #4, 1
    //   191: goto -> 176
    //   194: aload_0
    //   195: getfield a : Ljava/io/InputStream;
    //   198: aload_2
    //   199: iconst_0
    //   200: bipush #16
    //   202: invokevirtual read : ([BII)I
    //   205: istore_3
    //   206: iload_3
    //   207: iconst_m1
    //   208: if_icmpne -> 214
    //   211: goto -> 254
    //   214: bipush #15
    //   216: istore #4
    //   218: iload #4
    //   220: iflt -> 239
    //   223: aload_2
    //   224: iload #4
    //   226: baload
    //   227: ifeq -> 233
    //   230: goto -> 239
    //   233: iinc #4, -1
    //   236: goto -> 218
    //   239: iload #4
    //   241: iconst_1
    //   242: iadd
    //   243: istore_3
    //   244: aload_1
    //   245: aload_2
    //   246: iconst_0
    //   247: iload_3
    //   248: invokevirtual write : ([BII)V
    //   251: goto -> 168
    //   254: aload_0
    //   255: aload_1
    //   256: invokevirtual toString : ()Ljava/lang/String;
    //   259: putfield a : Ljava/lang/String;
    //   262: goto -> 276
    //   265: astore_1
    //   266: aload_0
    //   267: iconst_1
    //   268: putfield a : Z
    //   271: aload_0
    //   272: iconst_0
    //   273: putfield b : Z
    //   276: aload_0
    //   277: invokevirtual a : ()V
    //   280: aload_0
    //   281: aconst_null
    //   282: putfield a : Ljava/lang/Thread;
    //   285: aload_0
    //   286: iconst_0
    //   287: putfield b : Z
    //   290: getstatic GloftZOM2.a : LGloftZOM2;
    //   293: invokevirtual d : ()V
    //   296: return
    // Exception table:
    //   from	to	target	type
    //   0	119	265	java/lang/Exception
    //   120	262	265	java/lang/Exception
    //   127	142	145	finally
    //   145	148	145	finally
  }
}


/* Location:              /home/takurukagami/Downloads/ZombieInfection2_LG_GT500_EN_IGP_ATT_MRC_TS_128_GT505.jar!/l.class
 * Java compiler version: 1 (45.3)
 * JD-Core Version:       1.1.3
 */