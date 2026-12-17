import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.Image;

public class d {
  private static byte[] e = new byte[] { -119, 80, 78, 71, 13, 10, 26, 10 };
  
  private static byte[] f = new byte[] { 73, 72, 68, 82 };
  
  private static byte[] g = new byte[] { 80, 76, 84, 69 };
  
  private static byte[] h = new byte[] { 116, 82, 78, 83 };
  
  private static byte[] i = new byte[] { 73, 68, 65, 84 };
  
  private static byte[] j = new byte[] { 8, 3, 0, 0, 0 };
  
  private static byte[] k = new byte[] { 
      0, 0, 0, 0, 73, 69, 78, 68, -82, 66, 
      96, -126 };
  
  private static byte[] l = new byte[] { 120, -100, 1 };
  
  private static int[] b = new int[256];
  
  public static boolean a = Character.MIN_VALUE;
  
  private static boolean c = 0;
  
  private static int a = Character.MIN_VALUE;
  
  private static int e = false;
  
  private int f;
  
  static short[][] a;
  
  private static int[] c;
  
  private static int[] d;
  
  static d[][] a;
  
  private int g;
  
  private int h;
  
  private static final boolean d = false;
  
  private static int[] e = null;
  
  private boolean e;
  
  private static int i;
  
  private static int j;
  
  private static int k;
  
  private boolean f;
  
  private int l;
  
  private int m;
  
  private int n;
  
  private int o;
  
  private int p;
  
  private boolean g;
  
  private boolean h;
  
  private byte[] m;
  
  private short[][] c;
  
  private short a;
  
  private int q;
  
  private int[] f;
  
  private static short[] c;
  
  private static int r = -1;
  
  private static int s = -1;
  
  private static int t = -1;
  
  private static int u = -1;
  
  private static int v = -1;
  
  private static int w = false;
  
  static int[] a;
  
  private static int[] g;
  
  public int b;
  
  private short[] d;
  
  private short[] e = false;
  
  private short[] f = -1;
  
  private short[] g = -1;
  
  private short[] h;
  
  private short[] i;
  
  private byte[] n;
  
  public short[] a;
  
  private byte[] o;
  
  private short[] j;
  
  private byte[] p;
  
  private short[] k;
  
  private short[] l;
  
  private byte[] q;
  
  byte[] a;
  
  private short[] m;
  
  private short[] n;
  
  private byte[] r;
  
  private byte[] s;
  
  public short[] b;
  
  private byte[] t;
  
  private short[] o;
  
  private byte[] u;
  
  private short[] p;
  
  private short[] q;
  
  byte[] b;
  
  short[][] b;
  
  private int x;
  
  byte[] c;
  
  private int[] h = -1;
  
  private int y;
  
  private short[][] d;
  
  private int[][] a;
  
  private byte[] v;
  
  public int c;
  
  private int z;
  
  private int A;
  
  private boolean i;
  
  private boolean j;
  
  private int B;
  
  private short b;
  
  private int C;
  
  private int D;
  
  static int d = 'ð';
  
  private int[][][] a;
  
  private Image[][] a;
  
  private static int[] i = new int[] { 0, 2, 1, 3, 5, 7, 4, 6 };
  
  private static int[] j = new int[] { 1, 0, 3, 2, 6, 7, 4, 5 };
  
  private static int[] k = new int[] { 2, 3, 0, 1, 5, 4, 7, 6 };
  
  private static int[] l = new int[] { 4, 5, 6, 7, 3, 2, 1, 0 };
  
  byte[] d;
  
  private byte[] w;
  
  private int[] m;
  
  private static int E;
  
  private static int F;
  
  private static int G;
  
  private static int H;
  
  private static int[] n = new int[4];
  
  private static boolean k = true;
  
  static boolean b = false;
  
  static char a = '|';
  
  private int I;
  
  public final void b(byte[] paramArrayOfbyte, int paramInt) {
    // Byte code:
    //   0: aload_0
    //   1: aload_1
    //   2: iload_2
    //   3: ldc 16777215
    //   5: iconst_1
    //   6: aconst_null
    //   7: astore_0
    //   8: istore_0
    //   9: istore_3
    //   10: istore_2
    //   11: astore_1
    //   12: astore_0
    //   13: aload_1
    //   14: ifnonnull -> 18
    //   17: return
    //   18: iinc #2, 1
    //   21: iinc #2, 1
    //   24: aload_0
    //   25: aload_1
    //   26: iload_2
    //   27: iinc #2, 1
    //   30: baload
    //   31: sipush #255
    //   34: iand
    //   35: aload_1
    //   36: iload_2
    //   37: iinc #2, 1
    //   40: baload
    //   41: sipush #255
    //   44: iand
    //   45: bipush #8
    //   47: ishl
    //   48: iadd
    //   49: aload_1
    //   50: iload_2
    //   51: iinc #2, 1
    //   54: baload
    //   55: sipush #255
    //   58: iand
    //   59: bipush #16
    //   61: ishl
    //   62: iadd
    //   63: aload_1
    //   64: iload_2
    //   65: iinc #2, 1
    //   68: baload
    //   69: sipush #255
    //   72: iand
    //   73: bipush #24
    //   75: ishl
    //   76: iadd
    //   77: putfield y : I
    //   80: aload_0
    //   81: iload_2
    //   82: aload_1
    //   83: astore #5
    //   85: istore #4
    //   87: dup
    //   88: astore_2
    //   89: aload #5
    //   91: iload #4
    //   93: iinc #4, 1
    //   96: baload
    //   97: sipush #255
    //   100: iand
    //   101: aload #5
    //   103: iload #4
    //   105: iinc #4, 1
    //   108: baload
    //   109: sipush #255
    //   112: iand
    //   113: bipush #8
    //   115: ishl
    //   116: iadd
    //   117: i2s
    //   118: putfield b : I
    //   121: aload_2
    //   122: getfield b : I
    //   125: ifle -> 1588
    //   128: aload_2
    //   129: getfield y : I
    //   132: bipush #32
    //   134: iand
    //   135: ifeq -> 158
    //   138: aload_2
    //   139: aload_2
    //   140: getfield b : I
    //   143: newarray short
    //   145: putfield d : [S
    //   148: aload_2
    //   149: aload_2
    //   150: getfield b : I
    //   153: newarray short
    //   155: putfield e : [S
    //   158: aload_2
    //   159: aload_2
    //   160: getfield b : I
    //   163: newarray short
    //   165: putfield f : [S
    //   168: aload_2
    //   169: aload_2
    //   170: getfield b : I
    //   173: newarray short
    //   175: putfield g : [S
    //   178: iconst_0
    //   179: istore #6
    //   181: iconst_0
    //   182: istore #7
    //   184: aconst_null
    //   185: astore #8
    //   187: aload_2
    //   188: aload_2
    //   189: getfield b : I
    //   192: newarray byte
    //   194: putfield d : [B
    //   197: aload_2
    //   198: aload_2
    //   199: getfield b : I
    //   202: newarray int
    //   204: putfield m : [I
    //   207: aload_2
    //   208: getfield y : I
    //   211: iconst_4
    //   212: iand
    //   213: ifeq -> 226
    //   216: aload_2
    //   217: aload_2
    //   218: getfield b : I
    //   221: newarray byte
    //   223: putfield w : [B
    //   226: iconst_0
    //   227: istore #9
    //   229: iconst_0
    //   230: istore #10
    //   232: iconst_0
    //   233: istore #11
    //   235: iconst_0
    //   236: istore #12
    //   238: iconst_0
    //   239: istore #13
    //   241: iconst_0
    //   242: istore #14
    //   244: iconst_0
    //   245: istore #15
    //   247: iload #15
    //   249: aload_2
    //   250: getfield b : I
    //   253: if_icmpge -> 1382
    //   256: iconst_0
    //   257: istore #12
    //   259: iconst_0
    //   260: istore #13
    //   262: iconst_0
    //   263: istore #14
    //   265: aload #5
    //   267: iload #4
    //   269: baload
    //   270: sipush #255
    //   273: iand
    //   274: ifne -> 324
    //   277: iinc #4, 1
    //   280: aload_2
    //   281: getfield d : [B
    //   284: iload #15
    //   286: iconst_0
    //   287: bastore
    //   288: iconst_0
    //   289: istore #9
    //   291: iconst_1
    //   292: istore #10
    //   294: iconst_1
    //   295: istore #11
    //   297: aload_2
    //   298: getfield y : I
    //   301: iconst_4
    //   302: iand
    //   303: ifeq -> 688
    //   306: aload_2
    //   307: getfield w : [B
    //   310: iload #15
    //   312: aload #5
    //   314: iload #4
    //   316: iinc #4, 1
    //   319: baload
    //   320: bastore
    //   321: goto -> 688
    //   324: aload #5
    //   326: iload #4
    //   328: baload
    //   329: sipush #255
    //   332: iand
    //   333: sipush #255
    //   336: if_icmpne -> 362
    //   339: iinc #4, 1
    //   342: aload_2
    //   343: getfield d : [B
    //   346: iload #15
    //   348: iconst_1
    //   349: bastore
    //   350: iconst_1
    //   351: istore #9
    //   353: iconst_0
    //   354: istore #10
    //   356: iconst_1
    //   357: istore #11
    //   359: goto -> 688
    //   362: aload #5
    //   364: iload #4
    //   366: baload
    //   367: sipush #255
    //   370: iand
    //   371: sipush #254
    //   374: if_icmpne -> 400
    //   377: iinc #4, 1
    //   380: aload_2
    //   381: getfield d : [B
    //   384: iload #15
    //   386: iconst_2
    //   387: bastore
    //   388: iconst_1
    //   389: istore #9
    //   391: iconst_0
    //   392: istore #10
    //   394: iconst_1
    //   395: istore #11
    //   397: goto -> 688
    //   400: aload #5
    //   402: iload #4
    //   404: baload
    //   405: sipush #255
    //   408: iand
    //   409: sipush #253
    //   412: if_icmpne -> 438
    //   415: iinc #4, 1
    //   418: aload_2
    //   419: getfield d : [B
    //   422: iload #15
    //   424: iconst_5
    //   425: bastore
    //   426: iconst_0
    //   427: istore #9
    //   429: iconst_0
    //   430: istore #10
    //   432: iconst_1
    //   433: istore #11
    //   435: goto -> 688
    //   438: aload #5
    //   440: iload #4
    //   442: baload
    //   443: sipush #255
    //   446: iand
    //   447: sipush #252
    //   450: if_icmpne -> 479
    //   453: iinc #4, 1
    //   456: aload_2
    //   457: getfield d : [B
    //   460: iload #15
    //   462: iconst_3
    //   463: bastore
    //   464: iconst_1
    //   465: istore #9
    //   467: iconst_0
    //   468: istore #10
    //   470: iconst_1
    //   471: istore #11
    //   473: iconst_1
    //   474: istore #12
    //   476: goto -> 688
    //   479: aload #5
    //   481: iload #4
    //   483: baload
    //   484: sipush #255
    //   487: iand
    //   488: sipush #251
    //   491: if_icmpne -> 520
    //   494: iinc #4, 1
    //   497: aload_2
    //   498: getfield d : [B
    //   501: iload #15
    //   503: iconst_4
    //   504: bastore
    //   505: iconst_1
    //   506: istore #9
    //   508: iconst_0
    //   509: istore #10
    //   511: iconst_1
    //   512: istore #11
    //   514: iconst_1
    //   515: istore #12
    //   517: goto -> 688
    //   520: aload #5
    //   522: iload #4
    //   524: baload
    //   525: sipush #255
    //   528: iand
    //   529: sipush #250
    //   532: if_icmpne -> 562
    //   535: iinc #4, 1
    //   538: aload_2
    //   539: getfield d : [B
    //   542: iload #15
    //   544: bipush #6
    //   546: bastore
    //   547: iconst_1
    //   548: istore #9
    //   550: iconst_0
    //   551: istore #10
    //   553: iconst_0
    //   554: istore #11
    //   556: iconst_1
    //   557: istore #13
    //   559: goto -> 688
    //   562: aload #5
    //   564: iload #4
    //   566: baload
    //   567: sipush #255
    //   570: iand
    //   571: sipush #249
    //   574: if_icmpne -> 604
    //   577: iinc #4, 1
    //   580: aload_2
    //   581: getfield d : [B
    //   584: iload #15
    //   586: bipush #7
    //   588: bastore
    //   589: iconst_1
    //   590: istore #9
    //   592: iconst_0
    //   593: istore #10
    //   595: iconst_0
    //   596: istore #11
    //   598: iconst_1
    //   599: istore #13
    //   601: goto -> 688
    //   604: aload #5
    //   606: iload #4
    //   608: baload
    //   609: sipush #255
    //   612: iand
    //   613: sipush #248
    //   616: if_icmpne -> 646
    //   619: iinc #4, 1
    //   622: aload_2
    //   623: getfield d : [B
    //   626: iload #15
    //   628: bipush #8
    //   630: bastore
    //   631: iconst_1
    //   632: istore #9
    //   634: iconst_0
    //   635: istore #10
    //   637: iconst_1
    //   638: istore #11
    //   640: iconst_0
    //   641: istore #13
    //   643: goto -> 688
    //   646: aload #5
    //   648: iload #4
    //   650: baload
    //   651: sipush #255
    //   654: iand
    //   655: sipush #247
    //   658: if_icmpne -> 688
    //   661: iinc #4, 1
    //   664: aload_2
    //   665: getfield d : [B
    //   668: iload #15
    //   670: bipush #9
    //   672: bastore
    //   673: iconst_1
    //   674: istore #9
    //   676: iconst_1
    //   677: istore #14
    //   679: iconst_0
    //   680: istore #10
    //   682: iconst_1
    //   683: istore #11
    //   685: iconst_0
    //   686: istore #13
    //   688: iload #9
    //   690: ifeq -> 760
    //   693: aload_2
    //   694: getfield m : [I
    //   697: iload #15
    //   699: aload #5
    //   701: iload #4
    //   703: iinc #4, 1
    //   706: baload
    //   707: sipush #255
    //   710: iand
    //   711: aload #5
    //   713: iload #4
    //   715: iinc #4, 1
    //   718: baload
    //   719: sipush #255
    //   722: iand
    //   723: bipush #8
    //   725: ishl
    //   726: iadd
    //   727: aload #5
    //   729: iload #4
    //   731: iinc #4, 1
    //   734: baload
    //   735: sipush #255
    //   738: iand
    //   739: bipush #16
    //   741: ishl
    //   742: iadd
    //   743: aload #5
    //   745: iload #4
    //   747: iinc #4, 1
    //   750: baload
    //   751: sipush #255
    //   754: iand
    //   755: bipush #24
    //   757: ishl
    //   758: iadd
    //   759: iastore
    //   760: iload #14
    //   762: ifeq -> 889
    //   765: aload #8
    //   767: ifnonnull -> 779
    //   770: aload_2
    //   771: getfield b : I
    //   774: anewarray [S
    //   777: astore #8
    //   779: iconst_3
    //   780: newarray short
    //   782: astore #14
    //   784: aload #5
    //   786: iload #4
    //   788: iinc #4, 1
    //   791: baload
    //   792: sipush #255
    //   795: iand
    //   796: aload #5
    //   798: iload #4
    //   800: iinc #4, 1
    //   803: baload
    //   804: sipush #255
    //   807: iand
    //   808: bipush #8
    //   810: ishl
    //   811: iadd
    //   812: aload #5
    //   814: iload #4
    //   816: iinc #4, 1
    //   819: baload
    //   820: sipush #255
    //   823: iand
    //   824: bipush #16
    //   826: ishl
    //   827: iadd
    //   828: aload #5
    //   830: iload #4
    //   832: iinc #4, 1
    //   835: baload
    //   836: sipush #255
    //   839: iand
    //   840: bipush #24
    //   842: ishl
    //   843: iadd
    //   844: istore #16
    //   846: aload #14
    //   848: iconst_0
    //   849: iload #16
    //   851: i2s
    //   852: sastore
    //   853: aload #14
    //   855: iconst_1
    //   856: iload #16
    //   858: bipush #16
    //   860: ishr
    //   861: i2s
    //   862: sastore
    //   863: aload #14
    //   865: iconst_2
    //   866: aload #5
    //   868: iload #4
    //   870: iinc #4, 1
    //   873: baload
    //   874: i2s
    //   875: sastore
    //   876: aload #8
    //   878: iload #15
    //   880: aload #14
    //   882: aastore
    //   883: iinc #6, 1
    //   886: iinc #7, 3
    //   889: iload #10
    //   891: ifeq -> 976
    //   894: aload_2
    //   895: getfield y : I
    //   898: bipush #32
    //   900: iand
    //   901: ifeq -> 976
    //   904: aload_2
    //   905: getfield d : [S
    //   908: iload #15
    //   910: aload #5
    //   912: iload #4
    //   914: iinc #4, 1
    //   917: baload
    //   918: sipush #255
    //   921: iand
    //   922: aload #5
    //   924: iload #4
    //   926: iinc #4, 1
    //   929: baload
    //   930: sipush #255
    //   933: iand
    //   934: bipush #8
    //   936: ishl
    //   937: iadd
    //   938: i2s
    //   939: sastore
    //   940: aload_2
    //   941: getfield e : [S
    //   944: iload #15
    //   946: aload #5
    //   948: iload #4
    //   950: iinc #4, 1
    //   953: baload
    //   954: sipush #255
    //   957: iand
    //   958: aload #5
    //   960: iload #4
    //   962: iinc #4, 1
    //   965: baload
    //   966: sipush #255
    //   969: iand
    //   970: bipush #8
    //   972: ishl
    //   973: iadd
    //   974: i2s
    //   975: sastore
    //   976: iload #11
    //   978: ifeq -> 1106
    //   981: aload_2
    //   982: getfield y : I
    //   985: bipush #16
    //   987: iand
    //   988: ifne -> 1034
    //   991: aload_2
    //   992: getfield f : [S
    //   995: iload #15
    //   997: aload #5
    //   999: iload #4
    //   1001: iinc #4, 1
    //   1004: baload
    //   1005: sipush #255
    //   1008: iand
    //   1009: i2s
    //   1010: sastore
    //   1011: aload_2
    //   1012: getfield g : [S
    //   1015: iload #15
    //   1017: aload #5
    //   1019: iload #4
    //   1021: iinc #4, 1
    //   1024: baload
    //   1025: sipush #255
    //   1028: iand
    //   1029: i2s
    //   1030: sastore
    //   1031: goto -> 1106
    //   1034: aload_2
    //   1035: getfield f : [S
    //   1038: iload #15
    //   1040: aload #5
    //   1042: iload #4
    //   1044: iinc #4, 1
    //   1047: baload
    //   1048: sipush #255
    //   1051: iand
    //   1052: aload #5
    //   1054: iload #4
    //   1056: iinc #4, 1
    //   1059: baload
    //   1060: sipush #255
    //   1063: iand
    //   1064: bipush #8
    //   1066: ishl
    //   1067: iadd
    //   1068: i2s
    //   1069: sastore
    //   1070: aload_2
    //   1071: getfield g : [S
    //   1074: iload #15
    //   1076: aload #5
    //   1078: iload #4
    //   1080: iinc #4, 1
    //   1083: baload
    //   1084: sipush #255
    //   1087: iand
    //   1088: aload #5
    //   1090: iload #4
    //   1092: iinc #4, 1
    //   1095: baload
    //   1096: sipush #255
    //   1099: iand
    //   1100: bipush #8
    //   1102: ishl
    //   1103: iadd
    //   1104: i2s
    //   1105: sastore
    //   1106: iload #12
    //   1108: ifeq -> 1208
    //   1111: aload #8
    //   1113: ifnonnull -> 1125
    //   1116: aload_2
    //   1117: getfield b : I
    //   1120: anewarray [S
    //   1123: astore #8
    //   1125: iconst_2
    //   1126: newarray short
    //   1128: dup
    //   1129: astore #14
    //   1131: iconst_0
    //   1132: aload #5
    //   1134: iload #4
    //   1136: iinc #4, 1
    //   1139: baload
    //   1140: sipush #255
    //   1143: iand
    //   1144: aload #5
    //   1146: iload #4
    //   1148: iinc #4, 1
    //   1151: baload
    //   1152: sipush #255
    //   1155: iand
    //   1156: bipush #8
    //   1158: ishl
    //   1159: iadd
    //   1160: i2s
    //   1161: sastore
    //   1162: aload #14
    //   1164: iconst_1
    //   1165: aload #5
    //   1167: iload #4
    //   1169: iinc #4, 1
    //   1172: baload
    //   1173: sipush #255
    //   1176: iand
    //   1177: aload #5
    //   1179: iload #4
    //   1181: iinc #4, 1
    //   1184: baload
    //   1185: sipush #255
    //   1188: iand
    //   1189: bipush #8
    //   1191: ishl
    //   1192: iadd
    //   1193: i2s
    //   1194: sastore
    //   1195: aload #8
    //   1197: iload #15
    //   1199: aload #14
    //   1201: aastore
    //   1202: iinc #6, 1
    //   1205: iinc #7, 2
    //   1208: iload #13
    //   1210: ifeq -> 1376
    //   1213: aload #8
    //   1215: ifnonnull -> 1227
    //   1218: aload_2
    //   1219: getfield b : I
    //   1222: anewarray [S
    //   1225: astore #8
    //   1227: iconst_4
    //   1228: newarray short
    //   1230: dup
    //   1231: astore #14
    //   1233: iconst_0
    //   1234: aload #5
    //   1236: iload #4
    //   1238: iinc #4, 1
    //   1241: baload
    //   1242: sipush #255
    //   1245: iand
    //   1246: aload #5
    //   1248: iload #4
    //   1250: iinc #4, 1
    //   1253: baload
    //   1254: sipush #255
    //   1257: iand
    //   1258: bipush #8
    //   1260: ishl
    //   1261: iadd
    //   1262: i2s
    //   1263: sastore
    //   1264: aload #14
    //   1266: iconst_1
    //   1267: aload #5
    //   1269: iload #4
    //   1271: iinc #4, 1
    //   1274: baload
    //   1275: sipush #255
    //   1278: iand
    //   1279: aload #5
    //   1281: iload #4
    //   1283: iinc #4, 1
    //   1286: baload
    //   1287: sipush #255
    //   1290: iand
    //   1291: bipush #8
    //   1293: ishl
    //   1294: iadd
    //   1295: i2s
    //   1296: sastore
    //   1297: aload #14
    //   1299: iconst_2
    //   1300: aload #5
    //   1302: iload #4
    //   1304: iinc #4, 1
    //   1307: baload
    //   1308: sipush #255
    //   1311: iand
    //   1312: aload #5
    //   1314: iload #4
    //   1316: iinc #4, 1
    //   1319: baload
    //   1320: sipush #255
    //   1323: iand
    //   1324: bipush #8
    //   1326: ishl
    //   1327: iadd
    //   1328: i2s
    //   1329: sastore
    //   1330: aload #14
    //   1332: iconst_3
    //   1333: aload #5
    //   1335: iload #4
    //   1337: iinc #4, 1
    //   1340: baload
    //   1341: sipush #255
    //   1344: iand
    //   1345: aload #5
    //   1347: iload #4
    //   1349: iinc #4, 1
    //   1352: baload
    //   1353: sipush #255
    //   1356: iand
    //   1357: bipush #8
    //   1359: ishl
    //   1360: iadd
    //   1361: i2s
    //   1362: sastore
    //   1363: aload #8
    //   1365: iload #15
    //   1367: aload #14
    //   1369: aastore
    //   1370: iinc #6, 1
    //   1373: iinc #7, 4
    //   1376: iinc #15, 1
    //   1379: goto -> 247
    //   1382: iload #6
    //   1384: ifle -> 1588
    //   1387: aload_2
    //   1388: iload #7
    //   1390: newarray short
    //   1392: putfield h : [S
    //   1395: aload_2
    //   1396: iload #6
    //   1398: iconst_1
    //   1399: ishl
    //   1400: newarray short
    //   1402: putfield i : [S
    //   1405: iconst_0
    //   1406: istore #15
    //   1408: iconst_0
    //   1409: istore #14
    //   1411: iconst_0
    //   1412: istore #5
    //   1414: iload #5
    //   1416: aload_2
    //   1417: getfield b : I
    //   1420: if_icmpge -> 1588
    //   1423: aload_2
    //   1424: getfield d : [B
    //   1427: iload #5
    //   1429: baload
    //   1430: iconst_3
    //   1431: if_icmpeq -> 1445
    //   1434: aload_2
    //   1435: getfield d : [B
    //   1438: iload #5
    //   1440: baload
    //   1441: iconst_4
    //   1442: if_icmpne -> 1451
    //   1445: iconst_2
    //   1446: istore #16
    //   1448: goto -> 1502
    //   1451: aload_2
    //   1452: getfield d : [B
    //   1455: iload #5
    //   1457: baload
    //   1458: bipush #6
    //   1460: if_icmpeq -> 1475
    //   1463: aload_2
    //   1464: getfield d : [B
    //   1467: iload #5
    //   1469: baload
    //   1470: bipush #7
    //   1472: if_icmpne -> 1481
    //   1475: iconst_4
    //   1476: istore #16
    //   1478: goto -> 1502
    //   1481: aload_2
    //   1482: getfield d : [B
    //   1485: iload #5
    //   1487: baload
    //   1488: bipush #9
    //   1490: if_icmpne -> 1499
    //   1493: iconst_3
    //   1494: istore #16
    //   1496: goto -> 1502
    //   1499: iconst_m1
    //   1500: istore #16
    //   1502: iload #16
    //   1504: ifle -> 1578
    //   1507: aload_2
    //   1508: getfield i : [S
    //   1511: iload #15
    //   1513: iconst_1
    //   1514: ishl
    //   1515: iload #5
    //   1517: sastore
    //   1518: aload_2
    //   1519: getfield i : [S
    //   1522: iload #15
    //   1524: iconst_1
    //   1525: ishl
    //   1526: iconst_1
    //   1527: iadd
    //   1528: iload #14
    //   1530: sastore
    //   1531: iconst_0
    //   1532: istore #6
    //   1534: iload #6
    //   1536: iload #16
    //   1538: if_icmpge -> 1569
    //   1541: aload_2
    //   1542: getfield h : [S
    //   1545: iload #14
    //   1547: aload #8
    //   1549: iload #5
    //   1551: aaload
    //   1552: iload #6
    //   1554: saload
    //   1555: sastore
    //   1556: iload #14
    //   1558: iconst_1
    //   1559: iadd
    //   1560: i2s
    //   1561: istore #14
    //   1563: iinc #6, 1
    //   1566: goto -> 1534
    //   1569: aload #8
    //   1571: iload #5
    //   1573: aconst_null
    //   1574: aastore
    //   1575: iinc #15, 1
    //   1578: iload #5
    //   1580: iconst_1
    //   1581: iadd
    //   1582: i2s
    //   1583: istore #5
    //   1585: goto -> 1414
    //   1588: iload #4
    //   1590: istore_2
    //   1591: aload_0
    //   1592: iload_2
    //   1593: aload_1
    //   1594: astore #5
    //   1596: istore #4
    //   1598: astore_2
    //   1599: aload #5
    //   1601: iload #4
    //   1603: iinc #4, 1
    //   1606: baload
    //   1607: sipush #255
    //   1610: iand
    //   1611: aload #5
    //   1613: iload #4
    //   1615: iinc #4, 1
    //   1618: baload
    //   1619: sipush #255
    //   1622: iand
    //   1623: bipush #8
    //   1625: ishl
    //   1626: iadd
    //   1627: i2s
    //   1628: dup
    //   1629: istore #6
    //   1631: ifle -> 1875
    //   1634: aload_2
    //   1635: iload #6
    //   1637: newarray byte
    //   1639: putfield q : [B
    //   1642: aload_2
    //   1643: iload #6
    //   1645: newarray short
    //   1647: putfield m : [S
    //   1650: aload_2
    //   1651: iload #6
    //   1653: newarray short
    //   1655: putfield n : [S
    //   1658: aload_2
    //   1659: iload #6
    //   1661: newarray byte
    //   1663: putfield a : [B
    //   1666: aload_2
    //   1667: getfield y : I
    //   1670: sipush #16384
    //   1673: iand
    //   1674: ifeq -> 1685
    //   1677: aload_2
    //   1678: iload #6
    //   1680: newarray byte
    //   1682: putfield r : [B
    //   1685: iconst_0
    //   1686: istore #7
    //   1688: iload #7
    //   1690: iload #6
    //   1692: if_icmpge -> 1875
    //   1695: aload_2
    //   1696: getfield q : [B
    //   1699: iload #7
    //   1701: aload #5
    //   1703: iload #4
    //   1705: iinc #4, 1
    //   1708: baload
    //   1709: bastore
    //   1710: aload_2
    //   1711: getfield y : I
    //   1714: sipush #1024
    //   1717: iand
    //   1718: ifne -> 1756
    //   1721: aload_2
    //   1722: getfield m : [S
    //   1725: iload #7
    //   1727: aload #5
    //   1729: iload #4
    //   1731: iinc #4, 1
    //   1734: baload
    //   1735: i2s
    //   1736: sastore
    //   1737: aload_2
    //   1738: getfield n : [S
    //   1741: iload #7
    //   1743: aload #5
    //   1745: iload #4
    //   1747: iinc #4, 1
    //   1750: baload
    //   1751: i2s
    //   1752: sastore
    //   1753: goto -> 1828
    //   1756: aload_2
    //   1757: getfield m : [S
    //   1760: iload #7
    //   1762: aload #5
    //   1764: iload #4
    //   1766: iinc #4, 1
    //   1769: baload
    //   1770: sipush #255
    //   1773: iand
    //   1774: aload #5
    //   1776: iload #4
    //   1778: iinc #4, 1
    //   1781: baload
    //   1782: sipush #255
    //   1785: iand
    //   1786: bipush #8
    //   1788: ishl
    //   1789: iadd
    //   1790: i2s
    //   1791: sastore
    //   1792: aload_2
    //   1793: getfield n : [S
    //   1796: iload #7
    //   1798: aload #5
    //   1800: iload #4
    //   1802: iinc #4, 1
    //   1805: baload
    //   1806: sipush #255
    //   1809: iand
    //   1810: aload #5
    //   1812: iload #4
    //   1814: iinc #4, 1
    //   1817: baload
    //   1818: sipush #255
    //   1821: iand
    //   1822: bipush #8
    //   1824: ishl
    //   1825: iadd
    //   1826: i2s
    //   1827: sastore
    //   1828: aload_2
    //   1829: getfield y : I
    //   1832: sipush #16384
    //   1835: iand
    //   1836: ifeq -> 1854
    //   1839: aload_2
    //   1840: getfield r : [B
    //   1843: iload #7
    //   1845: aload #5
    //   1847: iload #4
    //   1849: iinc #4, 1
    //   1852: baload
    //   1853: bastore
    //   1854: aload_2
    //   1855: getfield a : [B
    //   1858: iload #7
    //   1860: aload #5
    //   1862: iload #4
    //   1864: iinc #4, 1
    //   1867: baload
    //   1868: bastore
    //   1869: iinc #7, 1
    //   1872: goto -> 1688
    //   1875: iload #4
    //   1877: istore_2
    //   1878: aload_0
    //   1879: iload_2
    //   1880: aload_1
    //   1881: astore #5
    //   1883: istore #4
    //   1885: dup
    //   1886: astore_2
    //   1887: getfield y : I
    //   1890: ldc 32768
    //   1892: iand
    //   1893: ifeq -> 2005
    //   1896: aload #5
    //   1898: iload #4
    //   1900: iinc #4, 1
    //   1903: baload
    //   1904: sipush #255
    //   1907: iand
    //   1908: aload #5
    //   1910: iload #4
    //   1912: iinc #4, 1
    //   1915: baload
    //   1916: sipush #255
    //   1919: iand
    //   1920: bipush #8
    //   1922: ishl
    //   1923: iadd
    //   1924: i2s
    //   1925: istore #6
    //   1927: aload_2
    //   1928: getfield y : I
    //   1931: sipush #1024
    //   1934: iand
    //   1935: ifne -> 1976
    //   1938: aload_2
    //   1939: iload #6
    //   1941: iconst_2
    //   1942: ishl
    //   1943: newarray byte
    //   1945: putfield p : [B
    //   1948: aload #5
    //   1950: iload #4
    //   1952: aload_2
    //   1953: getfield p : [B
    //   1956: iconst_0
    //   1957: iload #6
    //   1959: iconst_2
    //   1960: ishl
    //   1961: invokestatic arraycopy : (Ljava/lang/Object;ILjava/lang/Object;II)V
    //   1964: iload #4
    //   1966: iload #6
    //   1968: iconst_2
    //   1969: ishl
    //   1970: iadd
    //   1971: istore #4
    //   1973: goto -> 2005
    //   1976: aload_2
    //   1977: iload #6
    //   1979: iconst_2
    //   1980: ishl
    //   1981: newarray short
    //   1983: putfield k : [S
    //   1986: aload #5
    //   1988: iload #4
    //   1990: aload_2
    //   1991: getfield k : [S
    //   1994: iconst_0
    //   1995: iload #6
    //   1997: iconst_2
    //   1998: ishl
    //   1999: iconst_0
    //   2000: invokestatic a : ([BI[SIIZ)I
    //   2003: istore #4
    //   2005: aload #5
    //   2007: iload #4
    //   2009: iinc #4, 1
    //   2012: baload
    //   2013: sipush #255
    //   2016: iand
    //   2017: aload #5
    //   2019: iload #4
    //   2021: iinc #4, 1
    //   2024: baload
    //   2025: sipush #255
    //   2028: iand
    //   2029: bipush #8
    //   2031: ishl
    //   2032: iadd
    //   2033: i2s
    //   2034: dup
    //   2035: istore #6
    //   2037: ifle -> 2340
    //   2040: aload_2
    //   2041: iload #6
    //   2043: newarray byte
    //   2045: putfield n : [B
    //   2048: aload_2
    //   2049: iload #6
    //   2051: newarray short
    //   2053: putfield a : [S
    //   2056: aload_2
    //   2057: getfield y : I
    //   2060: ldc 32768
    //   2062: iand
    //   2063: ifeq -> 2076
    //   2066: aload_2
    //   2067: iload #6
    //   2069: iconst_1
    //   2070: iadd
    //   2071: newarray short
    //   2073: putfield l : [S
    //   2076: iconst_0
    //   2077: istore #8
    //   2079: iconst_0
    //   2080: istore #9
    //   2082: iload #9
    //   2084: iload #6
    //   2086: if_icmpge -> 2189
    //   2089: aload_2
    //   2090: getfield n : [B
    //   2093: iload #9
    //   2095: aload #5
    //   2097: iload #4
    //   2099: iinc #4, 1
    //   2102: baload
    //   2103: bastore
    //   2104: aload_2
    //   2105: getfield a : [S
    //   2108: iload #9
    //   2110: aload #5
    //   2112: iload #4
    //   2114: iinc #4, 1
    //   2117: baload
    //   2118: sipush #255
    //   2121: iand
    //   2122: aload #5
    //   2124: iload #4
    //   2126: iinc #4, 1
    //   2129: baload
    //   2130: sipush #255
    //   2133: iand
    //   2134: bipush #8
    //   2136: ishl
    //   2137: iadd
    //   2138: i2s
    //   2139: sastore
    //   2140: aload_2
    //   2141: getfield y : I
    //   2144: ldc 32768
    //   2146: iand
    //   2147: ifeq -> 2183
    //   2150: aload_2
    //   2151: getfield y : I
    //   2154: ldc 32768
    //   2156: iand
    //   2157: ifeq -> 2183
    //   2160: aload_2
    //   2161: getfield l : [S
    //   2164: iload #9
    //   2166: iload #8
    //   2168: sastore
    //   2169: iload #8
    //   2171: aload #5
    //   2173: iload #4
    //   2175: iinc #4, 1
    //   2178: baload
    //   2179: iadd
    //   2180: i2s
    //   2181: istore #8
    //   2183: iinc #9, 1
    //   2186: goto -> 2082
    //   2189: aload_2
    //   2190: getfield y : I
    //   2193: ldc 32768
    //   2195: iand
    //   2196: ifeq -> 2213
    //   2199: aload_2
    //   2200: getfield l : [S
    //   2203: aload_2
    //   2204: getfield l : [S
    //   2207: arraylength
    //   2208: iconst_1
    //   2209: isub
    //   2210: iload #8
    //   2212: sastore
    //   2213: aload_2
    //   2214: getfield y : I
    //   2217: sipush #4096
    //   2220: iand
    //   2221: ifne -> 2340
    //   2224: iload #6
    //   2226: iconst_2
    //   2227: ishl
    //   2228: istore #9
    //   2230: aload_2
    //   2231: getfield y : I
    //   2234: sipush #1024
    //   2237: iand
    //   2238: ifne -> 2280
    //   2241: aload_2
    //   2242: iload #9
    //   2244: newarray byte
    //   2246: putfield o : [B
    //   2249: iconst_0
    //   2250: istore #10
    //   2252: iload #10
    //   2254: iload #9
    //   2256: if_icmpge -> 2340
    //   2259: aload_2
    //   2260: getfield o : [B
    //   2263: iload #10
    //   2265: aload #5
    //   2267: iload #4
    //   2269: iinc #4, 1
    //   2272: baload
    //   2273: bastore
    //   2274: iinc #10, 1
    //   2277: goto -> 2252
    //   2280: aload_2
    //   2281: iload #9
    //   2283: newarray short
    //   2285: putfield j : [S
    //   2288: iconst_0
    //   2289: istore #10
    //   2291: iload #10
    //   2293: iload #9
    //   2295: if_icmpge -> 2340
    //   2298: aload_2
    //   2299: getfield j : [S
    //   2302: iload #10
    //   2304: aload #5
    //   2306: iload #4
    //   2308: iinc #4, 1
    //   2311: baload
    //   2312: sipush #255
    //   2315: iand
    //   2316: aload #5
    //   2318: iload #4
    //   2320: iinc #4, 1
    //   2323: baload
    //   2324: sipush #255
    //   2327: iand
    //   2328: bipush #8
    //   2330: ishl
    //   2331: iadd
    //   2332: i2s
    //   2333: sastore
    //   2334: iinc #10, 1
    //   2337: goto -> 2291
    //   2340: iload #4
    //   2342: istore_2
    //   2343: aload_0
    //   2344: iload_2
    //   2345: aload_1
    //   2346: astore #5
    //   2348: istore #4
    //   2350: astore_2
    //   2351: aload #5
    //   2353: iload #4
    //   2355: iinc #4, 1
    //   2358: baload
    //   2359: sipush #255
    //   2362: iand
    //   2363: aload #5
    //   2365: iload #4
    //   2367: iinc #4, 1
    //   2370: baload
    //   2371: sipush #255
    //   2374: iand
    //   2375: bipush #8
    //   2377: ishl
    //   2378: iadd
    //   2379: i2s
    //   2380: dup
    //   2381: istore #6
    //   2383: ifle -> 2674
    //   2386: aload_2
    //   2387: getfield y : I
    //   2390: ldc 2097152
    //   2392: iand
    //   2393: ifeq -> 2407
    //   2396: aload_2
    //   2397: iload #6
    //   2399: newarray short
    //   2401: putfield o : [S
    //   2404: goto -> 2415
    //   2407: aload_2
    //   2408: iload #6
    //   2410: newarray byte
    //   2412: putfield t : [B
    //   2415: aload_2
    //   2416: iload #6
    //   2418: newarray byte
    //   2420: putfield u : [B
    //   2423: aload_2
    //   2424: iload #6
    //   2426: newarray short
    //   2428: putfield p : [S
    //   2431: aload_2
    //   2432: iload #6
    //   2434: newarray short
    //   2436: putfield q : [S
    //   2439: aload_2
    //   2440: iload #6
    //   2442: newarray byte
    //   2444: putfield b : [B
    //   2447: iconst_0
    //   2448: istore #7
    //   2450: iload #7
    //   2452: iload #6
    //   2454: if_icmpge -> 2674
    //   2457: aload_2
    //   2458: getfield y : I
    //   2461: ldc 2097152
    //   2463: iand
    //   2464: ifeq -> 2506
    //   2467: aload_2
    //   2468: getfield o : [S
    //   2471: iload #7
    //   2473: aload #5
    //   2475: iload #4
    //   2477: iinc #4, 1
    //   2480: baload
    //   2481: sipush #255
    //   2484: iand
    //   2485: aload #5
    //   2487: iload #4
    //   2489: iinc #4, 1
    //   2492: baload
    //   2493: sipush #255
    //   2496: iand
    //   2497: bipush #8
    //   2499: ishl
    //   2500: iadd
    //   2501: i2s
    //   2502: sastore
    //   2503: goto -> 2521
    //   2506: aload_2
    //   2507: getfield t : [B
    //   2510: iload #7
    //   2512: aload #5
    //   2514: iload #4
    //   2516: iinc #4, 1
    //   2519: baload
    //   2520: bastore
    //   2521: aload_2
    //   2522: getfield u : [B
    //   2525: iload #7
    //   2527: aload #5
    //   2529: iload #4
    //   2531: iinc #4, 1
    //   2534: baload
    //   2535: bastore
    //   2536: aload_2
    //   2537: getfield y : I
    //   2540: ldc 262144
    //   2542: iand
    //   2543: ifne -> 2581
    //   2546: aload_2
    //   2547: getfield p : [S
    //   2550: iload #7
    //   2552: aload #5
    //   2554: iload #4
    //   2556: iinc #4, 1
    //   2559: baload
    //   2560: i2s
    //   2561: sastore
    //   2562: aload_2
    //   2563: getfield q : [S
    //   2566: iload #7
    //   2568: aload #5
    //   2570: iload #4
    //   2572: iinc #4, 1
    //   2575: baload
    //   2576: i2s
    //   2577: sastore
    //   2578: goto -> 2653
    //   2581: aload_2
    //   2582: getfield p : [S
    //   2585: iload #7
    //   2587: aload #5
    //   2589: iload #4
    //   2591: iinc #4, 1
    //   2594: baload
    //   2595: sipush #255
    //   2598: iand
    //   2599: aload #5
    //   2601: iload #4
    //   2603: iinc #4, 1
    //   2606: baload
    //   2607: sipush #255
    //   2610: iand
    //   2611: bipush #8
    //   2613: ishl
    //   2614: iadd
    //   2615: i2s
    //   2616: sastore
    //   2617: aload_2
    //   2618: getfield q : [S
    //   2621: iload #7
    //   2623: aload #5
    //   2625: iload #4
    //   2627: iinc #4, 1
    //   2630: baload
    //   2631: sipush #255
    //   2634: iand
    //   2635: aload #5
    //   2637: iload #4
    //   2639: iinc #4, 1
    //   2642: baload
    //   2643: sipush #255
    //   2646: iand
    //   2647: bipush #8
    //   2649: ishl
    //   2650: iadd
    //   2651: i2s
    //   2652: sastore
    //   2653: aload_2
    //   2654: getfield b : [B
    //   2657: iload #7
    //   2659: aload #5
    //   2661: iload #4
    //   2663: iinc #4, 1
    //   2666: baload
    //   2667: bastore
    //   2668: iinc #7, 1
    //   2671: goto -> 2450
    //   2674: iload #4
    //   2676: istore_2
    //   2677: aload_0
    //   2678: iload_2
    //   2679: aload_1
    //   2680: astore #5
    //   2682: istore #4
    //   2684: astore_2
    //   2685: aload #5
    //   2687: iload #4
    //   2689: iinc #4, 1
    //   2692: baload
    //   2693: sipush #255
    //   2696: iand
    //   2697: aload #5
    //   2699: iload #4
    //   2701: iinc #4, 1
    //   2704: baload
    //   2705: sipush #255
    //   2708: iand
    //   2709: bipush #8
    //   2711: ishl
    //   2712: iadd
    //   2713: i2s
    //   2714: dup
    //   2715: istore #6
    //   2717: ifle -> 2803
    //   2720: aload_2
    //   2721: iload #6
    //   2723: newarray byte
    //   2725: putfield s : [B
    //   2728: aload_2
    //   2729: iload #6
    //   2731: newarray short
    //   2733: putfield b : [S
    //   2736: iconst_0
    //   2737: istore #8
    //   2739: iload #8
    //   2741: iload #6
    //   2743: if_icmpge -> 2803
    //   2746: aload_2
    //   2747: getfield s : [B
    //   2750: iload #8
    //   2752: aload #5
    //   2754: iload #4
    //   2756: iinc #4, 1
    //   2759: baload
    //   2760: bastore
    //   2761: aload_2
    //   2762: getfield b : [S
    //   2765: iload #8
    //   2767: aload #5
    //   2769: iload #4
    //   2771: iinc #4, 1
    //   2774: baload
    //   2775: sipush #255
    //   2778: iand
    //   2779: aload #5
    //   2781: iload #4
    //   2783: iinc #4, 1
    //   2786: baload
    //   2787: sipush #255
    //   2790: iand
    //   2791: bipush #8
    //   2793: ishl
    //   2794: iadd
    //   2795: i2s
    //   2796: sastore
    //   2797: iinc #8, 1
    //   2800: goto -> 2739
    //   2803: iload #4
    //   2805: istore_2
    //   2806: aload_0
    //   2807: getfield b : I
    //   2810: ifgt -> 2814
    //   2813: return
    //   2814: aload_0
    //   2815: getfield y : I
    //   2818: ldc 16777216
    //   2820: iand
    //   2821: ifeq -> 3998
    //   2824: aload_0
    //   2825: iload_2
    //   2826: aload_1
    //   2827: iload_3
    //   2828: iconst_1
    //   2829: istore #7
    //   2831: istore #6
    //   2833: astore #5
    //   2835: istore #4
    //   2837: dup
    //   2838: astore_2
    //   2839: getfield y : I
    //   2842: ldc 16777216
    //   2844: iand
    //   2845: ifeq -> 3995
    //   2848: iload #4
    //   2850: aload #5
    //   2852: arraylength
    //   2853: if_icmpge -> 3995
    //   2856: aload #5
    //   2858: iload #4
    //   2860: iinc #4, 1
    //   2863: baload
    //   2864: sipush #255
    //   2867: iand
    //   2868: aload #5
    //   2870: iload #4
    //   2872: iinc #4, 1
    //   2875: baload
    //   2876: sipush #255
    //   2879: iand
    //   2880: bipush #8
    //   2882: ishl
    //   2883: iadd
    //   2884: i2s
    //   2885: istore #8
    //   2887: aload_2
    //   2888: aload #5
    //   2890: iload #4
    //   2892: iinc #4, 1
    //   2895: baload
    //   2896: sipush #255
    //   2899: iand
    //   2900: putfield c : I
    //   2903: aload_2
    //   2904: aload #5
    //   2906: iload #4
    //   2908: iinc #4, 1
    //   2911: baload
    //   2912: sipush #255
    //   2915: iand
    //   2916: putfield z : I
    //   2919: aload_2
    //   2920: getfield z : I
    //   2923: ifne -> 2933
    //   2926: aload_2
    //   2927: sipush #256
    //   2930: putfield z : I
    //   2933: aload_2
    //   2934: getfield a : [[I
    //   2937: ifnonnull -> 2949
    //   2940: aload_2
    //   2941: bipush #16
    //   2943: anewarray [I
    //   2946: putfield a : [[I
    //   2949: iconst_0
    //   2950: istore #9
    //   2952: iload #9
    //   2954: aload_2
    //   2955: getfield c : I
    //   2958: if_icmpge -> 3535
    //   2961: aload_2
    //   2962: getfield a : [[I
    //   2965: iload #9
    //   2967: aload_2
    //   2968: getfield z : I
    //   2971: newarray int
    //   2973: aastore
    //   2974: iload #8
    //   2976: sipush #-30584
    //   2979: if_icmpne -> 3101
    //   2982: iconst_0
    //   2983: istore #10
    //   2985: iload #10
    //   2987: aload_2
    //   2988: getfield z : I
    //   2991: if_icmpge -> 3529
    //   2994: aload #5
    //   2996: iload #4
    //   2998: iinc #4, 1
    //   3001: baload
    //   3002: sipush #255
    //   3005: iand
    //   3006: aload #5
    //   3008: iload #4
    //   3010: iinc #4, 1
    //   3013: baload
    //   3014: sipush #255
    //   3017: iand
    //   3018: bipush #8
    //   3020: ishl
    //   3021: iadd
    //   3022: aload #5
    //   3024: iload #4
    //   3026: iinc #4, 1
    //   3029: baload
    //   3030: sipush #255
    //   3033: iand
    //   3034: bipush #16
    //   3036: ishl
    //   3037: iadd
    //   3038: aload #5
    //   3040: iload #4
    //   3042: iinc #4, 1
    //   3045: baload
    //   3046: sipush #255
    //   3049: iand
    //   3050: bipush #24
    //   3052: ishl
    //   3053: iadd
    //   3054: dup
    //   3055: istore #11
    //   3057: ldc -16777216
    //   3059: iand
    //   3060: ldc -16777216
    //   3062: if_icmpeq -> 3083
    //   3065: aload_2
    //   3066: iconst_1
    //   3067: putfield i : Z
    //   3070: iload #11
    //   3072: ldc -16777216
    //   3074: iand
    //   3075: ifeq -> 3083
    //   3078: aload_2
    //   3079: iconst_1
    //   3080: putfield j : Z
    //   3083: aload_2
    //   3084: getfield a : [[I
    //   3087: iload #9
    //   3089: aaload
    //   3090: iload #10
    //   3092: iload #11
    //   3094: iastore
    //   3095: iinc #10, 1
    //   3098: goto -> 2985
    //   3101: iload #8
    //   3103: sipush #17476
    //   3106: if_icmpne -> 3265
    //   3109: iconst_0
    //   3110: istore #10
    //   3112: iload #10
    //   3114: aload_2
    //   3115: getfield z : I
    //   3118: if_icmpge -> 3529
    //   3121: aload #5
    //   3123: iload #4
    //   3125: iinc #4, 1
    //   3128: baload
    //   3129: sipush #255
    //   3132: iand
    //   3133: aload #5
    //   3135: iload #4
    //   3137: iinc #4, 1
    //   3140: baload
    //   3141: sipush #255
    //   3144: iand
    //   3145: bipush #8
    //   3147: ishl
    //   3148: iadd
    //   3149: i2s
    //   3150: dup
    //   3151: istore #11
    //   3153: ldc 61440
    //   3155: iand
    //   3156: ldc 61440
    //   3158: if_icmpeq -> 3179
    //   3161: aload_2
    //   3162: iconst_1
    //   3163: putfield i : Z
    //   3166: iload #11
    //   3168: ldc 61440
    //   3170: iand
    //   3171: ifeq -> 3179
    //   3174: aload_2
    //   3175: iconst_1
    //   3176: putfield j : Z
    //   3179: aload_2
    //   3180: getfield a : [[I
    //   3183: iload #9
    //   3185: aaload
    //   3186: iload #10
    //   3188: iload #11
    //   3190: ldc 61440
    //   3192: iand
    //   3193: bipush #16
    //   3195: ishl
    //   3196: iload #11
    //   3198: ldc 61440
    //   3200: iand
    //   3201: bipush #12
    //   3203: ishl
    //   3204: ior
    //   3205: iload #11
    //   3207: sipush #3840
    //   3210: iand
    //   3211: bipush #12
    //   3213: ishl
    //   3214: ior
    //   3215: iload #11
    //   3217: sipush #3840
    //   3220: iand
    //   3221: bipush #8
    //   3223: ishl
    //   3224: ior
    //   3225: iload #11
    //   3227: sipush #240
    //   3230: iand
    //   3231: bipush #8
    //   3233: ishl
    //   3234: ior
    //   3235: iload #11
    //   3237: sipush #240
    //   3240: iand
    //   3241: iconst_4
    //   3242: ishl
    //   3243: ior
    //   3244: iload #11
    //   3246: bipush #15
    //   3248: iand
    //   3249: iconst_4
    //   3250: ishl
    //   3251: ior
    //   3252: iload #11
    //   3254: bipush #15
    //   3256: iand
    //   3257: ior
    //   3258: iastore
    //   3259: iinc #10, 1
    //   3262: goto -> 3112
    //   3265: iload #8
    //   3267: sipush #21781
    //   3270: if_icmpne -> 3398
    //   3273: iconst_0
    //   3274: istore #10
    //   3276: iload #10
    //   3278: aload_2
    //   3279: getfield z : I
    //   3282: if_icmpge -> 3529
    //   3285: aload #5
    //   3287: iload #4
    //   3289: iinc #4, 1
    //   3292: baload
    //   3293: sipush #255
    //   3296: iand
    //   3297: aload #5
    //   3299: iload #4
    //   3301: iinc #4, 1
    //   3304: baload
    //   3305: sipush #255
    //   3308: iand
    //   3309: bipush #8
    //   3311: ishl
    //   3312: iadd
    //   3313: i2s
    //   3314: istore #11
    //   3316: ldc -16777216
    //   3318: istore #12
    //   3320: iload #11
    //   3322: ldc 32768
    //   3324: iand
    //   3325: ldc 32768
    //   3327: if_icmpeq -> 3338
    //   3330: iconst_0
    //   3331: istore #12
    //   3333: aload_2
    //   3334: iconst_1
    //   3335: putfield i : Z
    //   3338: iload #12
    //   3340: iload #11
    //   3342: sipush #31744
    //   3345: iand
    //   3346: bipush #9
    //   3348: ishl
    //   3349: ior
    //   3350: iload #11
    //   3352: sipush #992
    //   3355: iand
    //   3356: bipush #6
    //   3358: ishl
    //   3359: ior
    //   3360: iload #11
    //   3362: bipush #31
    //   3364: iand
    //   3365: iconst_3
    //   3366: ishl
    //   3367: ior
    //   3368: dup
    //   3369: istore #13
    //   3371: ldc 16253176
    //   3373: if_icmpne -> 3380
    //   3376: ldc 16711935
    //   3378: istore #13
    //   3380: aload_2
    //   3381: getfield a : [[I
    //   3384: iload #9
    //   3386: aaload
    //   3387: iload #10
    //   3389: iload #13
    //   3391: iastore
    //   3392: iinc #10, 1
    //   3395: goto -> 3276
    //   3398: iload #8
    //   3400: sipush #25861
    //   3403: if_icmpne -> 3529
    //   3406: iconst_0
    //   3407: istore #10
    //   3409: iload #10
    //   3411: aload_2
    //   3412: getfield z : I
    //   3415: if_icmpge -> 3529
    //   3418: aload #5
    //   3420: iload #4
    //   3422: iinc #4, 1
    //   3425: baload
    //   3426: sipush #255
    //   3429: iand
    //   3430: aload #5
    //   3432: iload #4
    //   3434: iinc #4, 1
    //   3437: baload
    //   3438: sipush #255
    //   3441: iand
    //   3442: bipush #8
    //   3444: ishl
    //   3445: iadd
    //   3446: i2s
    //   3447: istore #11
    //   3449: ldc -16777216
    //   3451: istore #12
    //   3453: iload #11
    //   3455: ldc 65535
    //   3457: iand
    //   3458: ldc 63519
    //   3460: if_icmpne -> 3471
    //   3463: iconst_0
    //   3464: istore #12
    //   3466: aload_2
    //   3467: iconst_1
    //   3468: putfield i : Z
    //   3471: iload #12
    //   3473: iload #11
    //   3475: ldc 63488
    //   3477: iand
    //   3478: bipush #8
    //   3480: ishl
    //   3481: ior
    //   3482: iload #11
    //   3484: sipush #2016
    //   3487: iand
    //   3488: iconst_5
    //   3489: ishl
    //   3490: ior
    //   3491: iload #11
    //   3493: bipush #31
    //   3495: iand
    //   3496: iconst_3
    //   3497: ishl
    //   3498: ior
    //   3499: dup
    //   3500: istore #13
    //   3502: ldc 16253176
    //   3504: if_icmpne -> 3511
    //   3507: ldc 16711935
    //   3509: istore #13
    //   3511: aload_2
    //   3512: getfield a : [[I
    //   3515: iload #9
    //   3517: aaload
    //   3518: iload #10
    //   3520: iload #13
    //   3522: iastore
    //   3523: iinc #10, 1
    //   3526: goto -> 3409
    //   3529: iinc #9, 1
    //   3532: goto -> 2952
    //   3535: aload_2
    //   3536: aload #5
    //   3538: iload #4
    //   3540: iinc #4, 1
    //   3543: baload
    //   3544: sipush #255
    //   3547: iand
    //   3548: aload #5
    //   3550: iload #4
    //   3552: iinc #4, 1
    //   3555: baload
    //   3556: sipush #255
    //   3559: iand
    //   3560: bipush #8
    //   3562: ishl
    //   3563: iadd
    //   3564: i2s
    //   3565: putfield b : S
    //   3568: aload_2
    //   3569: getfield b : S
    //   3572: sipush #25840
    //   3575: if_icmpeq -> 3588
    //   3578: aload_2
    //   3579: getfield b : S
    //   3582: sipush #-22976
    //   3585: if_icmpne -> 3650
    //   3588: aload_2
    //   3589: getfield z : I
    //   3592: iconst_1
    //   3593: isub
    //   3594: istore #9
    //   3596: aload_2
    //   3597: iconst_1
    //   3598: putfield C : I
    //   3601: aload_2
    //   3602: iconst_0
    //   3603: putfield D : I
    //   3606: iload #9
    //   3608: ifeq -> 3640
    //   3611: iload #9
    //   3613: iconst_1
    //   3614: ishr
    //   3615: istore #9
    //   3617: aload_2
    //   3618: dup
    //   3619: getfield C : I
    //   3622: iconst_1
    //   3623: ishl
    //   3624: putfield C : I
    //   3627: aload_2
    //   3628: dup
    //   3629: getfield D : I
    //   3632: iconst_1
    //   3633: iadd
    //   3634: putfield D : I
    //   3637: goto -> 3606
    //   3640: aload_2
    //   3641: dup
    //   3642: getfield C : I
    //   3645: iconst_1
    //   3646: isub
    //   3647: putfield C : I
    //   3650: aload_2
    //   3651: getfield b : I
    //   3654: ifle -> 3995
    //   3657: aload_2
    //   3658: aload_2
    //   3659: getfield b : I
    //   3662: newarray int
    //   3664: putfield h : [I
    //   3667: iconst_0
    //   3668: istore #9
    //   3670: iload #4
    //   3672: istore #10
    //   3674: iconst_0
    //   3675: istore #11
    //   3677: iload #11
    //   3679: aload_2
    //   3680: getfield b : I
    //   3683: if_icmpge -> 3822
    //   3686: aload_2
    //   3687: getfield y : I
    //   3690: sipush #128
    //   3693: iand
    //   3694: ifeq -> 3762
    //   3697: aload #5
    //   3699: iload #4
    //   3701: iinc #4, 1
    //   3704: baload
    //   3705: sipush #255
    //   3708: iand
    //   3709: aload #5
    //   3711: iload #4
    //   3713: iinc #4, 1
    //   3716: baload
    //   3717: sipush #255
    //   3720: iand
    //   3721: bipush #8
    //   3723: ishl
    //   3724: iadd
    //   3725: aload #5
    //   3727: iload #4
    //   3729: iinc #4, 1
    //   3732: baload
    //   3733: sipush #255
    //   3736: iand
    //   3737: bipush #16
    //   3739: ishl
    //   3740: iadd
    //   3741: aload #5
    //   3743: iload #4
    //   3745: iinc #4, 1
    //   3748: baload
    //   3749: sipush #255
    //   3752: iand
    //   3753: bipush #24
    //   3755: ishl
    //   3756: iadd
    //   3757: istore #12
    //   3759: goto -> 3793
    //   3762: aload #5
    //   3764: iload #4
    //   3766: iinc #4, 1
    //   3769: baload
    //   3770: sipush #255
    //   3773: iand
    //   3774: aload #5
    //   3776: iload #4
    //   3778: iinc #4, 1
    //   3781: baload
    //   3782: sipush #255
    //   3785: iand
    //   3786: bipush #8
    //   3788: ishl
    //   3789: iadd
    //   3790: i2s
    //   3791: istore #12
    //   3793: aload_2
    //   3794: getfield h : [I
    //   3797: iload #11
    //   3799: iload #9
    //   3801: iastore
    //   3802: iload #9
    //   3804: iload #12
    //   3806: iadd
    //   3807: istore #9
    //   3809: iload #4
    //   3811: iload #12
    //   3813: iadd
    //   3814: istore #4
    //   3816: iinc #11, 1
    //   3819: goto -> 3677
    //   3822: iload #10
    //   3824: istore #4
    //   3826: aload_2
    //   3827: iload #9
    //   3829: newarray byte
    //   3831: putfield c : [B
    //   3834: iconst_0
    //   3835: istore #9
    //   3837: iload #9
    //   3839: aload_2
    //   3840: getfield b : I
    //   3843: if_icmpge -> 3995
    //   3846: aload_2
    //   3847: getfield y : I
    //   3850: sipush #128
    //   3853: iand
    //   3854: ifeq -> 3922
    //   3857: aload #5
    //   3859: iload #4
    //   3861: iinc #4, 1
    //   3864: baload
    //   3865: sipush #255
    //   3868: iand
    //   3869: aload #5
    //   3871: iload #4
    //   3873: iinc #4, 1
    //   3876: baload
    //   3877: sipush #255
    //   3880: iand
    //   3881: bipush #8
    //   3883: ishl
    //   3884: iadd
    //   3885: aload #5
    //   3887: iload #4
    //   3889: iinc #4, 1
    //   3892: baload
    //   3893: sipush #255
    //   3896: iand
    //   3897: bipush #16
    //   3899: ishl
    //   3900: iadd
    //   3901: aload #5
    //   3903: iload #4
    //   3905: iinc #4, 1
    //   3908: baload
    //   3909: sipush #255
    //   3912: iand
    //   3913: bipush #24
    //   3915: ishl
    //   3916: iadd
    //   3917: istore #10
    //   3919: goto -> 3953
    //   3922: aload #5
    //   3924: iload #4
    //   3926: iinc #4, 1
    //   3929: baload
    //   3930: sipush #255
    //   3933: iand
    //   3934: aload #5
    //   3936: iload #4
    //   3938: iinc #4, 1
    //   3941: baload
    //   3942: sipush #255
    //   3945: iand
    //   3946: bipush #8
    //   3948: ishl
    //   3949: iadd
    //   3950: i2s
    //   3951: istore #10
    //   3953: aload #5
    //   3955: iload #4
    //   3957: aload_2
    //   3958: iload #9
    //   3960: istore_3
    //   3961: dup
    //   3962: astore_1
    //   3963: getfield c : [B
    //   3966: aload_2
    //   3967: iload #9
    //   3969: istore_3
    //   3970: dup
    //   3971: astore_1
    //   3972: getfield h : [I
    //   3975: iload_3
    //   3976: iaload
    //   3977: iload #10
    //   3979: invokestatic arraycopy : (Ljava/lang/Object;ILjava/lang/Object;II)V
    //   3982: iload #4
    //   3984: iload #10
    //   3986: iadd
    //   3987: istore #4
    //   3989: iinc #9, 1
    //   3992: goto -> 3837
    //   3995: iload #4
    //   3997: pop
    //   3998: aload_0
    //   3999: bipush #25
    //   4001: anewarray [S
    //   4004: putfield b : [[S
    //   4007: aload_0
    //   4008: iconst_m1
    //   4009: putfield x : I
    //   4012: aload_0
    //   4013: getfield y : I
    //   4016: sipush #4096
    //   4019: iand
    //   4020: ifeq -> 4264
    //   4023: aload_0
    //   4024: invokevirtual c : ()I
    //   4027: dup
    //   4028: istore_1
    //   4029: ifle -> 4289
    //   4032: iconst_0
    //   4033: istore_2
    //   4034: aload_0
    //   4035: getfield y : I
    //   4038: sipush #1024
    //   4041: iand
    //   4042: ifne -> 4159
    //   4045: aload_0
    //   4046: getfield B : I
    //   4049: iconst_4
    //   4050: iand
    //   4051: ifne -> 4159
    //   4054: aload_0
    //   4055: iload_1
    //   4056: iconst_2
    //   4057: ishl
    //   4058: newarray byte
    //   4060: putfield o : [B
    //   4063: iconst_0
    //   4064: istore_3
    //   4065: iload_3
    //   4066: iload_1
    //   4067: if_icmpge -> 4289
    //   4070: aload_0
    //   4071: getstatic d.n : [I
    //   4074: iload_3
    //   4075: iconst_0
    //   4076: iconst_0
    //   4077: iconst_0
    //   4078: invokevirtual b : ([IIIII)V
    //   4081: aload_0
    //   4082: getfield o : [B
    //   4085: iload_2
    //   4086: iinc #2, 1
    //   4089: getstatic d.n : [I
    //   4092: iconst_0
    //   4093: iaload
    //   4094: i2b
    //   4095: bastore
    //   4096: aload_0
    //   4097: getfield o : [B
    //   4100: iload_2
    //   4101: iinc #2, 1
    //   4104: getstatic d.n : [I
    //   4107: iconst_1
    //   4108: iaload
    //   4109: i2b
    //   4110: bastore
    //   4111: aload_0
    //   4112: getfield o : [B
    //   4115: iload_2
    //   4116: iinc #2, 1
    //   4119: getstatic d.n : [I
    //   4122: iconst_2
    //   4123: iaload
    //   4124: getstatic d.n : [I
    //   4127: iconst_0
    //   4128: iaload
    //   4129: isub
    //   4130: i2b
    //   4131: bastore
    //   4132: aload_0
    //   4133: getfield o : [B
    //   4136: iload_2
    //   4137: iinc #2, 1
    //   4140: getstatic d.n : [I
    //   4143: iconst_3
    //   4144: iaload
    //   4145: getstatic d.n : [I
    //   4148: iconst_1
    //   4149: iaload
    //   4150: isub
    //   4151: i2b
    //   4152: bastore
    //   4153: iinc #3, 1
    //   4156: goto -> 4065
    //   4159: aload_0
    //   4160: iload_1
    //   4161: iconst_2
    //   4162: ishl
    //   4163: newarray short
    //   4165: putfield j : [S
    //   4168: iconst_0
    //   4169: istore_3
    //   4170: iload_3
    //   4171: iload_1
    //   4172: if_icmpge -> 4289
    //   4175: aload_0
    //   4176: getstatic d.n : [I
    //   4179: iload_3
    //   4180: iconst_0
    //   4181: iconst_0
    //   4182: iconst_0
    //   4183: invokevirtual b : ([IIIII)V
    //   4186: aload_0
    //   4187: getfield j : [S
    //   4190: iload_2
    //   4191: iinc #2, 1
    //   4194: getstatic d.n : [I
    //   4197: iconst_0
    //   4198: iaload
    //   4199: i2s
    //   4200: sastore
    //   4201: aload_0
    //   4202: getfield j : [S
    //   4205: iload_2
    //   4206: iinc #2, 1
    //   4209: getstatic d.n : [I
    //   4212: iconst_1
    //   4213: iaload
    //   4214: i2s
    //   4215: sastore
    //   4216: aload_0
    //   4217: getfield j : [S
    //   4220: iload_2
    //   4221: iinc #2, 1
    //   4224: getstatic d.n : [I
    //   4227: iconst_2
    //   4228: iaload
    //   4229: getstatic d.n : [I
    //   4232: iconst_0
    //   4233: iaload
    //   4234: isub
    //   4235: i2s
    //   4236: sastore
    //   4237: aload_0
    //   4238: getfield j : [S
    //   4241: iload_2
    //   4242: iinc #2, 1
    //   4245: getstatic d.n : [I
    //   4248: iconst_3
    //   4249: iaload
    //   4250: getstatic d.n : [I
    //   4253: iconst_1
    //   4254: iaload
    //   4255: isub
    //   4256: i2s
    //   4257: sastore
    //   4258: iinc #3, 1
    //   4261: goto -> 4170
    //   4264: aload_0
    //   4265: getfield B : I
    //   4268: iconst_4
    //   4269: iand
    //   4270: ifeq -> 4289
    //   4273: aload_0
    //   4274: iconst_0
    //   4275: istore #4
    //   4277: dup
    //   4278: astore_2
    //   4279: dup
    //   4280: getfield B : I
    //   4283: bipush #-5
    //   4285: iand
    //   4286: putfield B : I
    //   4289: return
    //   4290: pop
    //   4291: return
    // Exception table:
    //   from	to	target	type
    //   18	2813	4290	java/lang/Exception
    //   2814	4289	4290	java/lang/Exception
  }
  
  final void a() {
    boolean bool = true;
    d d1;
    (d1 = this).v = null;
    this.d = null;
    this.a = null;
    this.c = null;
    this.h = null;
  }
  
  final void a(int paramInt, byte[] paramArrayOfbyte) {
    if (this.b[paramInt] == null) {
      this.b[paramInt] = new short[this.b];
      for (byte b1 = 0; b1 < this.b; b1++)
        this.b[paramInt][b1] = (short)b1; 
    } 
    if (paramArrayOfbyte == null)
      return; 
    byte b = 0;
    while (b < paramArrayOfbyte.length) {
      int i = (paramArrayOfbyte[b++] & 0xFF) + ((paramArrayOfbyte[b++] & 0xFF) << 8);
      int j = (paramArrayOfbyte[b++] & 0xFF) + ((paramArrayOfbyte[b++] & 0xFF) << 8);
      this.b[paramInt][i] = (short)j;
    } 
  }
  
  final void a(int paramInt) {
    this.x = paramInt;
  }
  
  public final int a(int paramInt1, int paramInt2) {
    return this.u[this.b[paramInt1] + paramInt2] & 0xFF;
  }
  
  final int a(int paramInt1, int paramInt2, int paramInt3) {
    int i = this.b[this.b[paramInt1] + paramInt2] & 0xF;
    if ((paramInt3 & 0x1) != 0)
      i = j[i & 0x7] | i & 0xFFFFFFF8; 
    if ((paramInt3 & 0x2) != 0)
      i = k[i & 0x7] | i & 0xFFFFFFF8; 
    if ((paramInt3 & 0x4) != 0)
      i = l[i & 0x7] | i & 0xFFFFFFF8; 
    return i;
  }
  
  public final int a(int paramInt) {
    return this.s[paramInt] & 0xFF;
  }
  
  final int b(int paramInt) {
    return this.n[paramInt] & 0xFF;
  }
  
  final int c(int paramInt) {
    return this.d[paramInt];
  }
  
  public final int d(int paramInt) {
    return this.f[paramInt] & 0xFFFF;
  }
  
  private int l(int paramInt) {
    return this.g[paramInt] & 0xFFFF;
  }
  
  final int e(int paramInt) {
    return this.p[paramInt];
  }
  
  final int b(int paramInt1, int paramInt2) {
    paramInt1 = this.b[paramInt1] + paramInt2;
    paramInt1 = paramInt1;
    return (this = this).p[paramInt1];
  }
  
  final int f(int paramInt) {
    return this.q[paramInt];
  }
  
  final int c(int paramInt1, int paramInt2) {
    paramInt1 = this.b[paramInt1] + paramInt2;
    paramInt1 = paramInt1;
    return (this = this).q[paramInt1];
  }
  
  final int g(int paramInt) {
    return ((this.y & 0x400) == 0 && (this.B & 0x4) == 0) ? (this.o[(paramInt << 2) + 2] & 0xFF) : (this.j[(paramInt << 2) + 2] & 0xFFFF);
  }
  
  final int h(int paramInt) {
    return ((this.y & 0x400) == 0 && (this.B & 0x4) == 0) ? (this.o[(paramInt << 2) + 3] & 0xFF) : (this.j[(paramInt << 2) + 3] & 0xFFFF);
  }
  
  final int d(int paramInt1, int paramInt2) {
    paramInt1 = this.a[paramInt1] + paramInt2;
    paramInt2 = this.a[paramInt1] & 0xFF;
    int i;
    return i = (i = this.q[paramInt1] & 0xFF) | (paramInt2 & 0xC0) << 2;
  }
  
  final int e(int paramInt1, int paramInt2) {
    return this.a[this.a[paramInt1] + paramInt2] & 0xFF;
  }
  
  final int f(int paramInt1, int paramInt2) {
    paramInt1 = this.a[paramInt1] + paramInt2;
    return (this = this).m[paramInt1];
  }
  
  final int g(int paramInt1, int paramInt2) {
    paramInt1 = this.a[paramInt1] + paramInt2;
    return (this = this).n[paramInt1];
  }
  
  final int h(int paramInt1, int paramInt2) {
    return d(d(paramInt1, paramInt2));
  }
  
  final int i(int paramInt1, int paramInt2) {
    return l(d(paramInt1, paramInt2));
  }
  
  final int j(int paramInt1, int paramInt2) {
    paramInt2 = this.b[paramInt1] + paramInt2;
    if ((this.y & 0x200000) != 0) {
      paramInt1 = this.o[paramInt2];
    } else {
      paramInt1 = this.t[paramInt2] & 0xFF;
    } 
    if ((this.y & 0x200000) == 0)
      paramInt1 |= (this.b[paramInt2] & 0xC0) << 2; 
    return paramInt1;
  }
  
  public final void b(int[] paramArrayOfint, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    boolean bool2 = false;
    paramInt4 = 0;
    paramInt3 = paramInt3;
    paramInt2 = paramInt2;
    paramInt1 = paramInt1;
    paramArrayOfint = paramArrayOfint;
    boolean bool1 = true;
    bool1 = false;
    paramInt4 = paramInt4;
    paramInt3 = paramInt3;
    paramInt2 = paramInt2;
    paramInt1 = paramInt1;
    paramArrayOfint = paramArrayOfint;
    d d2 = this;
    d d1 = d2;
    E = Integer.MAX_VALUE;
    F = Integer.MAX_VALUE;
    G = Integer.MIN_VALUE;
    H = Integer.MIN_VALUE;
    w = true;
    a((Graphics)null, paramInt1, paramInt2, paramInt3, paramInt4);
    w = false;
    paramArrayOfint[0] = E;
    paramArrayOfint[1] = F;
    paramArrayOfint[2] = G;
    paramArrayOfint[3] = H;
  }
  
  final void b(int[] paramArrayOfint, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5) {
    E = Integer.MAX_VALUE;
    F = Integer.MAX_VALUE;
    G = Integer.MIN_VALUE;
    H = Integer.MIN_VALUE;
    w = true;
    b((Graphics)null, paramInt1, paramInt2, paramInt3, paramInt4, paramInt5);
    w = false;
    paramArrayOfint[0] = E;
    paramArrayOfint[1] = F;
    paramArrayOfint[2] = G;
    paramArrayOfint[3] = H;
  }
  
  final int a() {
    return this.b;
  }
  
  final int b() {
    return (this.s == null) ? 0 : this.s.length;
  }
  
  final int c() {
    return (this.n == null) ? 0 : this.n.length;
  }
  
  final int d() {
    return c();
  }
  
  private boolean a(int paramInt) {
    return (this.h == null) ? false : (!(this.c == null));
  }
  
  final int i(int paramInt) {
    return (this.l != null) ? (this.l[paramInt + 1] - this.l[paramInt]) : 0;
  }
  
  final void b(int paramInt1, int paramInt2, int[] paramArrayOfint, int paramInt3) {
    if (this.l != null && paramArrayOfint != null) {
      int i = this.l[paramInt1];
      if ((paramInt1 = (paramInt1 = this.l[paramInt1 + 1]) - i) > 0 && paramInt2 < paramInt1) {
        i = i + paramInt2 << 2;
        if ((this.y & 0x400) != 0) {
          if (this.k != null) {
            paramArrayOfint[0] = this.k[i];
            paramArrayOfint[1] = this.k[i + 1];
            paramArrayOfint[2] = this.k[i + 2] & 0xFFFF;
            paramArrayOfint[3] = this.k[i + 3] & 0xFFFF;
          } 
        } else if (this.p != null) {
          paramArrayOfint[0] = this.p[i];
          paramArrayOfint[1] = this.p[i + 1];
          paramArrayOfint[2] = this.p[i + 2] & 0xFF;
          paramArrayOfint[3] = this.p[i + 3] & 0xFF;
        } 
        if ((paramInt3 & 0x1) != 0)
          paramArrayOfint[0] = -paramArrayOfint[0] - paramArrayOfint[2]; 
        if ((paramInt3 & 0x2) != 0) {
          paramArrayOfint[1] = -paramArrayOfint[1] - paramArrayOfint[3];
          return;
        } 
      } else {
        paramArrayOfint[0] = 0;
        paramArrayOfint[1] = 0;
        paramArrayOfint[2] = 0;
        paramArrayOfint[3] = 0;
      } 
    } 
  }
  
  final void a(int paramInt1, int paramInt2, int paramInt3, int[] paramArrayOfint, int paramInt4) {
    boolean bool = false;
    paramInt4 = 0;
    paramArrayOfint = paramArrayOfint;
    paramInt3 = paramInt3;
    paramInt2 = 0;
    paramInt1 = paramInt1;
    d d1;
    paramInt1 = (d1 = this).b[paramInt1] + paramInt2;
    if ((this.y & 0x200000) != 0) {
      paramInt2 = this.o[paramInt1];
    } else {
      paramInt2 = this.t[paramInt1] & 0xFF;
    } 
    if ((this.y & 0x200000) == 0)
      paramInt2 |= (this.b[paramInt1] & 0xC0) << 2; 
    b(paramInt2, paramInt3, paramArrayOfint, paramInt4 ^ this.b[paramInt1] & 0xF);
  }
  
  public static int[] a(int[] paramArrayOfint) {
    if (paramArrayOfint == null || paramArrayOfint != a) {
      if (a == null)
        a = new int[15000]; 
      return a;
    } 
    if (paramArrayOfint == null || paramArrayOfint != g) {
      if (g == null)
        g = (short[])new int[15000]; 
      return (int[])g;
    } 
    return null;
  }
  
  public final int e() {
    return this.c;
  }
  
  final int j(int paramInt) {
    return (this.d != null && this.d[paramInt] != 0 && this.m != null) ? this.m[paramInt] : 0;
  }
  
  public final void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5) {
    a(paramGraphics, paramInt1, paramInt2, paramInt3, paramInt4, paramInt5, 0, 0);
  }
  
  public final void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6, int paramInt7) {
    paramInt1 = this.b[paramInt1] + paramInt2;
    if ((this.y & 0x200000) != 0) {
      paramInt2 = this.o[paramInt1];
    } else {
      paramInt2 = this.t[paramInt1] & 0xFF;
    } 
    if ((this.y & 0x200000) == 0)
      paramInt2 |= (this.b[paramInt1] & 0xC0) << 2; 
    int j = paramInt1;
    d d1;
    paramInt6 = (d1 = this).p[j];
    j = paramInt1;
    int i = (d1 = this).q[j];
    j = this.b[paramInt1] & 0xF;
    if ((paramInt5 & 0x1) != 0) {
      j = j[j & 0x7] | j & 0xFFFFFFF8;
      paramInt6 = -paramInt6;
    } 
    if ((paramInt5 & 0x2) != 0) {
      j = k[j & 0x7] | j & 0xFFFFFFF8;
      i = -i;
    } 
    if ((paramInt5 & 0x4) != 0) {
      j = l[j & 0x7] | j & 0xFFFFFFF8;
      paramInt1 = paramInt6;
      paramInt6 = -i;
      i = paramInt1;
    } 
    a(paramGraphics, paramInt2, paramInt3 + paramInt6, paramInt4 + i, j, 0, 0);
  }
  
  public final void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    a(paramGraphics, paramInt1, paramInt2, paramInt3, paramInt4, 0, 0);
  }
  
  public final void b(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6, int paramInt7) {
    if ((this.y & 0x400) == 0 && (this.B & 0x4) == 0) {
      n[0] = this.o[192];
      n[1] = this.o[193];
      n[2] = (this.o[194] & 0xFF) + n[0];
      n[3] = (this.o[195] & 0xFF) + n[1];
    } else {
      n[0] = this.j[192];
      n[1] = this.j[193];
      n[2] = (this.j[194] & 0xFFFF) + n[0];
      n[3] = (this.j[195] & 0xFFFF) + n[1];
    } 
    if ((paramInt7 & 0x4) != 0) {
      paramInt2 -= n[0];
    } else if ((paramInt7 & 0x1) != 0) {
      paramInt2 -= n[0] + (n[2] - n[0] >> 1);
    } else if ((paramInt7 & 0x8) != 0) {
      paramInt2 -= n[2];
    } 
    if ((paramInt7 & 0x10) != 0) {
      paramInt3 -= n[1];
    } else if ((paramInt7 & 0x2) != 0) {
      paramInt3 -= n[1] + (n[3] - n[1] >> 1);
    } else if ((paramInt7 & 0x20) != 0) {
      paramInt3 -= n[3];
    } 
    a(paramGraphics, 48, paramInt2, paramInt3, 0, paramInt5, paramInt6);
  }
  
  final void a(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6) {
    int i = 0;
    if ((i = b(paramInt1)) > 0)
      if ((this.B & 0x2) != 0) {
        int j = 0;
        for (byte b = 0; b < i; b++) {
          int k = d(paramInt1, b);
          int m = k;
          byte b1;
          d d1;
          if ((b1 = (d1 = this).d[m]) == 5 && k < 32) {
            j = 1 << k;
          } else if (false) {
            c(paramGraphics, paramInt1, b, paramInt2, paramInt3, paramInt4, paramInt5, paramInt6);
          } 
        } 
      } else {
        for (byte b = 0; b < i; b++)
          c(paramGraphics, paramInt1, b, paramInt2, paramInt3, paramInt4, paramInt5, paramInt6); 
      }  
  }
  
  final void b(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5) {
    c(paramGraphics, paramInt1, paramInt2, paramInt3, paramInt4, paramInt5, 0, 0);
  }
  
  private void c(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6, int paramInt7) {
    boolean bool;
    paramInt1 = this.a[paramInt1] + paramInt2;
    paramInt2 = this.a[paramInt1] & 0xFF;
    int i = (i = this.q[paramInt1] & 0xFF) | (paramInt2 & 0xC0) << 2;
    if ((this.y & 0x4000) != 0)
      this.A = this.r[paramInt1] & 0xFF; 
    int j = i;
    if ((paramInt2 & 0x10) == 0 && this.x >= 0)
      bool = this.b[this.x][i]; 
    int k = 0;
    boolean bool1 = false;
    int n = 0;
    int i1 = 0;
    if ((paramInt2 & 0x10) == 0) {
      n = d(bool);
      i1 = l(bool);
    } 
    int i2 = paramInt1;
    d d1;
    k = (d1 = this).m[i2];
    i2 = paramInt1;
    int m = (d1 = this).n[i2];
    if ((paramInt2 & 0x4) != 0) {
      paramInt1 = n;
      n = i1;
      i1 = paramInt1;
    } 
    if ((paramInt5 & 0x1) != 0) {
      paramInt2 = j[paramInt2 & 0x7] | paramInt2 & 0xFFFFFFF8;
      k = -k - n;
    } 
    if ((paramInt5 & 0x2) != 0) {
      paramInt2 = k[paramInt2 & 0x7] | paramInt2 & 0xFFFFFFF8;
      m = -m - i1;
    } 
    if ((paramInt5 & 0x4) != 0) {
      paramInt2 = l[paramInt2 & 0x7] | paramInt2 & 0xFFFFFFF8;
      paramInt1 = k;
      k = -m - i1;
      m = paramInt1;
    } 
    paramInt3 += k;
    paramInt4 += m;
    if ((paramInt2 & 0x10) != 0) {
      a(paramGraphics, bool, paramInt3, paramInt4, paramInt2 & 0xF, paramInt6, paramInt7);
      return;
    } 
    b(paramGraphics, j, paramInt3, paramInt4, paramInt2 & 0xF);
  }
  
  public final void a(int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    g(paramInt1);
    if (!this.b)
      return; 
    if (paramInt3 == -1)
      paramInt3 = this.b - 1; 
    if ((this.y & 0x1000008) != 0) {
      paramInt4 = this.A;
      this.A = paramInt1;
      for (paramInt2 = paramInt2; paramInt2 <= paramInt3; paramInt2++) {
        if (this.d[paramInt2] == 0) {
          int i = d(paramInt2);
          int j = l(paramInt2);
          int[] arrayOfInt;
          if (i > 0 && j > 0 && (arrayOfInt = a(paramInt2)) != null) {
            int i1 = paramInt2;
            int n = paramInt1;
            int m = j;
            int k = i;
            int[] arrayOfInt1 = arrayOfInt;
            d d1 = this;
            int i2 = k * m;
            boolean bool = false;
            for (byte b = 0; b < i2; b++) {
              if ((arrayOfInt1[b] & 0xFF000000) != -16777216) {
                bool = true;
                break;
              } 
            } 
            d1.a[n][i1] = f.a(arrayOfInt1, k, m, bool);
          } 
        } 
      } 
      this.A = paramInt4;
    } 
  }
  
  private void g(int paramInt) {
    if (this.a == null)
      this.a = new Image[this.c][]; 
    if (this.a[paramInt] == null)
      this.a[paramInt] = new Image[this.b]; 
  }
  
  final void a(int paramInt1, int paramInt2) {
    if (this.a != null && paramInt1 < this.a.length) {
      if (paramInt2 == -1) {
        this.a[paramInt1] = null;
        return;
      } 
      if (this.a[paramInt1] != null)
        this.a[paramInt1][paramInt2] = null; 
    } 
  }
  
  final void b() {
    if (this.a != null) {
      for (byte b = 0; b < this.a.length; b++)
        this.a[b] = null; 
      this.a = null;
    } 
  }
  
  private int m(int paramInt) {
    if (this.i != null)
      for (byte b = 0; b < this.i.length; b += 2) {
        if (this.i[b] == paramInt)
          return this.i[b + 1]; 
      }  
    return -1;
  }
  
  public final void b(Graphics paramGraphics, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    boolean bool;
    int i = paramInt2;
    int j = paramInt3;
    if (this.x >= 0)
      bool = this.b[this.x][paramInt1]; 
    int k = d(bool);
    int m = l(bool);
    int n = k;
    int i1 = m;
    if ((paramInt4 & 0x4) != 0) {
      int i2 = k;
      k = m;
      m = i2;
    } 
    if (this.d[bool] != 0 && paramGraphics != null) {
      int i2;
      int i3;
      int i4;
      int i5;
      paramGraphics.setColor(this.m[bool]);
      switch (this.d[bool]) {
        case 2:
          if ((this.m[bool] & 0xFF000000) == -16777216 || (this.m[bool] & 0xFF000000) == 0) {
            f.d(paramGraphics, paramInt2, paramInt3, k, m);
            return;
          } 
          f.c(this.m[bool]);
          f.f(paramGraphics, paramInt2, paramInt3, k, m);
          return;
        case 1:
          k--;
          f.b(paramInt2, paramInt3, k, --m);
          return;
        case 3:
        case 4:
          if ((i2 = m(bool)) != -1) {
            int i6 = this.h[i2];
            int i7 = this.h[i2 + 1];
            if ((paramInt4 & 0x1) != 0)
              i6 = 90 - i6; 
            if ((paramInt4 & 0x2) != 0) {
              i6 = -i6;
              i7 = -i7;
            } 
            if ((paramInt4 & 0x4) != 0)
              i6 -= 90; 
            if (this.d[bool] == 3) {
              f.b(paramInt2, paramInt3, k, m, i6, i7);
              return;
            } 
            f.a(paramInt2, paramInt3, k, m, i6, i7);
            return;
          } 
          break;
        case 6:
        case 7:
          if ((i2 = m(bool)) != -1) {
            int i6 = this.h[i2];
            int i7 = this.h[i2 + 1];
            int i8 = this.h[i2 + 2];
            int i9 = this.h[i2 + 3];
            if ((paramInt4 & 0x1) != 0) {
              i6 = -i6;
              i8 = -i8;
              paramInt2 += (f.b(i6) > f.b(i8)) ? f.b(i6) : f.b(i8);
            } 
            if ((paramInt4 & 0x2) != 0) {
              i7 = -i7;
              i9 = -i9;
              paramInt3 += (f.b(i7) > f.b(i9)) ? f.b(i7) : f.b(i9);
            } 
            if ((paramInt4 & 0x4) != 0) {
              int i10 = (f.b(i7) > f.b(i9)) ? f.b(i7) : f.b(i9);
              k = paramInt3 - j;
              paramInt3 = j + paramInt2 - i;
              paramInt2 = i - k + i10;
              paramInt4 = i6;
              i6 = -i7;
              i7 = paramInt4;
              paramInt4 = i8;
              i8 = -i9;
              i9 = paramInt4;
            } 
            if (this.d[bool] == 6) {
              paramGraphics.drawLine(paramInt2, paramInt3, paramInt2 + i6, paramInt3 + i7);
              paramGraphics.drawLine(paramInt2 + i6, paramInt3 + i7, paramInt2 + i8, paramInt3 + i9);
              paramGraphics.drawLine(paramInt2, paramInt3, paramInt2 + i8, paramInt3 + i9);
              return;
            } 
            paramGraphics.fillTriangle(paramInt2, paramInt3, paramInt2 + i6, paramInt3 + i7, paramInt2 + i8, paramInt3 + i9);
            return;
          } 
          break;
        case 8:
          i2 = paramInt2;
          i3 = paramInt2 + k;
          i4 = paramInt3;
          i5 = paramInt3 + m;
          if ((paramInt4 & 0x1) != 0) {
            i2 = i3;
            i3 = i;
          } 
          if ((paramInt4 & 0x2) != 0) {
            i4 = i5;
            i5 = j;
          } 
          if ((paramInt4 & 0x4) != 0) {
            int i6 = i2;
            i2 = i3;
            i3 = i6;
          } 
          f.c(paramGraphics, i2, i4, i3, i5);
          return;
        case 9:
          if ((i2 = m(bool)) != -1) {
            i3 = this.m[bool];
            i4 = (i4 = this.h[i2] & 0xFFFF) | this.h[i2 + 1] << 16 & 0xFFFF0000;
            i5 = this.h[i2 + 2];
            int i6 = k;
            int i7 = m;
            if ((paramInt4 & 0x1) != 0 && i5 < 2) {
              k = i3;
              i3 = i4;
              i4 = k;
            } 
            if ((paramInt4 & 0x2) != 0 && i5 > 1) {
              k = i3;
              i3 = i4;
              i4 = k;
            } 
            if (i5 == 0) {
              i5 = 4;
            } else if (i5 == 1) {
              i5 = 8;
            } else if (i5 == 2) {
              i5 = 16;
            } else {
              i5 = 32;
            } 
            if ((paramInt4 & 0x4) != 0)
              if (i5 == 4) {
                i5 = 16;
              } else if (i5 == 8) {
                i5 = 32;
              } else if (i5 == 16) {
                i5 = 8;
              } else if (i5 == 32) {
                i5 = 4;
              }  
            f.a(paramInt2, paramInt3, i6, i7, i3, i4, i5);
          } 
          break;
      } 
      return;
    } 
    if (w == true) {
      if (this.d[bool] == 5) {
        paramInt2 -= k >> 1;
        paramInt3 -= m >> 1;
      } 
      if (paramInt2 < E)
        E = paramInt2; 
      if (paramInt3 < F)
        F = paramInt3; 
      if (paramInt2 + k > G)
        G = paramInt2 + k; 
      if (paramInt3 + m > H)
        H = paramInt3 + m; 
      return;
    } 
    if (k <= 0 || m <= 0)
      return; 
    if (f.a(paramGraphics)) {
      int i2 = f.a(paramGraphics);
      int i3 = f.b(paramGraphics);
      int i4 = f.c(paramGraphics);
      int i5 = f.d(paramGraphics);
      int i6 = k;
      int i7 = m;
      if (i + i6 < i2 || j + i7 < i3 || i >= i2 + i4 || j >= i3 + i5)
        return; 
    } 
    Object object1 = null;
    Object object2 = null;
    if ((this.y & 0x1000008) != 0) {
      d d2;
      char c1;
      char c2;
      Image image2;
      if (this.a != null && this.a[this.A] != null)
        c2 = this.a[this.A][bool]; 
      if (this.a != null && this.a[this.A] != null)
        c1 = this.a[this.A][bool]; 
      int[] arrayOfInt = this.i;
      if (c2 == null) {
        int[] arrayOfInt1;
        char c;
        if ((c = c1) == null)
          arrayOfInt1 = a(bool); 
        if (arrayOfInt1 == null)
          return; 
        if (this.f >= null) {
          if (this.a == null) {
            this.a = new Image[this.c][];
            for (i = 0; i < this.c; i++)
              this.a[i] = new Image[this.b]; 
          } 
          if ((paramInt4 & 0x4) != 0) {
            image2 = f.a(arrayOfInt1, m, k, this.i);
          } else {
            image2 = f.a(arrayOfInt1, k, m, this.i);
          } 
          a(bool, image2);
          int i3 = 0;
          i3 = 0;
          i3 = i[paramInt4 & 0x7];
          i3 = m;
          i3 = k;
          i3 = paramInt3;
          i3 = paramInt2;
          image1 = image2;
          d2 = this;
          if (!(image1 == null)) {
            if (i[paramInt4 & 0x7] == 0) {
              paramGraphics.drawImage(image2, paramInt2, paramInt3, 0);
              return;
            } 
            if ((paramInt4 & 0x4) != 0) {
              paramGraphics.drawRegion(image2, 0, 0, m, k, i[paramInt4 & 0x7], paramInt2, paramInt3, 0);
              return;
            } 
            paramGraphics.drawRegion(image2, 0, 0, k, m, i[paramInt4 & 0x7], paramInt2, paramInt3, 0);
          } 
          return;
        } 
        f.a(paramGraphics, arrayOfInt1, 0, n, paramInt2, paramInt3, n, i1, arrayOfInt, arrayOfInt, paramInt4);
        return;
      } 
      k = d(image1);
      m = l(image1);
      a(image1, image2);
      int i2 = 0;
      i2 = 0;
      i2 = i[paramInt4 & 0x7];
      i2 = m;
      i2 = k;
      i2 = paramInt3;
      i2 = paramInt2;
      Image image1 = image2;
      d d1 = this;
      if (!(image1 == null)) {
        if (i[paramInt4 & 0x7] == 0) {
          paramGraphics.drawImage(image2, paramInt2, paramInt3, 0);
          return;
        } 
        paramGraphics.drawRegion(image2, 0, 0, k, m, i[paramInt4 & 0x7], paramInt2, paramInt3, 0);
      } 
    } 
  }
  
  public static void b(int paramInt) {
    a = new short[4][];
    a = new d[4][];
    c = new int[4];
    d = (byte[])new int[4];
  }
  
  public static void b(int paramInt1, int paramInt2) {
    d[paramInt1] = paramInt2;
    a[paramInt1] = new short[paramInt2];
    a[paramInt1] = new d[paramInt2];
    for (paramInt2 = 0; paramInt2 < (a[paramInt1]).length; paramInt2++)
      a[paramInt1][paramInt2] = -1; 
  }
  
  public static void c(int paramInt) {
    // Byte code:
    //   0: getstatic d.a : [[S
    //   3: iload_0
    //   4: aconst_null
    //   5: aastore
    //   6: getstatic d.a : [[Ld;
    //   9: iload_0
    //   10: aconst_null
    //   11: aastore
    //   12: getstatic d.c : [I
    //   15: iload_0
    //   16: iconst_0
    //   17: iastore
    //   18: getstatic d.d : [I
    //   21: iload_0
    //   22: iconst_0
    //   23: iastore
    //   24: return
  }
  
  public final void d(int paramInt) {
    this.f = paramInt;
    if (this.a == null) {
      this.a = new Image[this.c][];
      for (paramInt = 0; paramInt < this.c; paramInt++)
        this.a[paramInt] = new Image[this.b]; 
    } 
  }
  
  private final void a(int paramInt, Object paramObject) {
    // Byte code:
    //   0: aload_0
    //   1: iload_1
    //   2: iconst_0
    //   3: aload_2
    //   4: astore_2
    //   5: istore_0
    //   6: istore_1
    //   7: dup
    //   8: astore_0
    //   9: getfield f : I
    //   12: iflt -> 178
    //   15: aload_0
    //   16: getfield a : [[Ljavax/microedition/lcdui/Image;
    //   19: aload_0
    //   20: getfield A : I
    //   23: aaload
    //   24: iload_1
    //   25: aaload
    //   26: ifnonnull -> 178
    //   29: getstatic d.c : [I
    //   32: aload_0
    //   33: getfield f : I
    //   36: iaload
    //   37: istore_3
    //   38: getstatic d.a : [[S
    //   41: aload_0
    //   42: getfield f : I
    //   45: aaload
    //   46: iload_3
    //   47: saload
    //   48: dup
    //   49: istore #4
    //   51: bipush #10
    //   53: ishr
    //   54: istore #5
    //   56: iload #4
    //   58: sipush #1023
    //   61: iand
    //   62: istore #6
    //   64: iload #4
    //   66: iflt -> 97
    //   69: getstatic d.a : [[Ld;
    //   72: aload_0
    //   73: getfield f : I
    //   76: aaload
    //   77: iload_3
    //   78: aaload
    //   79: dup
    //   80: astore #4
    //   82: ifnull -> 97
    //   85: aload #4
    //   87: getfield a : [[Ljavax/microedition/lcdui/Image;
    //   90: iload #5
    //   92: aaload
    //   93: iload #6
    //   95: aconst_null
    //   96: aastore
    //   97: iload_1
    //   98: sipush #1023
    //   101: iand
    //   102: aload_0
    //   103: getfield A : I
    //   106: bipush #10
    //   108: ishl
    //   109: iadd
    //   110: i2s
    //   111: istore #4
    //   113: getstatic d.a : [[S
    //   116: aload_0
    //   117: getfield f : I
    //   120: aaload
    //   121: iload_3
    //   122: iload #4
    //   124: sastore
    //   125: getstatic d.a : [[Ld;
    //   128: aload_0
    //   129: getfield f : I
    //   132: aaload
    //   133: iload_3
    //   134: aload_0
    //   135: aastore
    //   136: getstatic d.c : [I
    //   139: aload_0
    //   140: getfield f : I
    //   143: getstatic d.c : [I
    //   146: aload_0
    //   147: getfield f : I
    //   150: iaload
    //   151: iconst_1
    //   152: iadd
    //   153: getstatic d.d : [I
    //   156: aload_0
    //   157: getfield f : I
    //   160: iaload
    //   161: irem
    //   162: iastore
    //   163: aload_0
    //   164: getfield a : [[Ljavax/microedition/lcdui/Image;
    //   167: aload_0
    //   168: getfield A : I
    //   171: aaload
    //   172: iload_1
    //   173: aload_2
    //   174: checkcast javax/microedition/lcdui/Image
    //   177: aastore
    //   178: return
  }
  
  private int[] a(int paramInt) {
    int i = paramInt;
    i = paramInt;
    d d1;
    return (a(paramInt) && a((d1 = this).c, (d1 = this).h[i], d(paramInt), l(paramInt))) ? a : null;
  }
  
  private boolean a(byte[] paramArrayOfbyte, int paramInt1, int paramInt2, int paramInt3) {
    // Byte code:
    //   0: iconst_0
    //   1: istore #5
    //   3: iload_3
    //   4: iload #4
    //   6: imul
    //   7: istore_3
    //   8: getstatic d.a : [I
    //   11: ifnonnull -> 22
    //   14: sipush #15000
    //   17: newarray int
    //   19: putstatic d.a : [I
    //   22: aconst_null
    //   23: astore #4
    //   25: aload_0
    //   26: getfield a : [[I
    //   29: ifnonnull -> 34
    //   32: iconst_0
    //   33: ireturn
    //   34: aload_0
    //   35: getfield a : [[I
    //   38: aload_0
    //   39: getfield A : I
    //   42: aaload
    //   43: dup
    //   44: astore #4
    //   46: ifnonnull -> 51
    //   49: iconst_0
    //   50: ireturn
    //   51: iconst_0
    //   52: istore #6
    //   54: aload_0
    //   55: getfield b : S
    //   58: sipush #25840
    //   61: if_icmpne -> 127
    //   64: iload #5
    //   66: iload_3
    //   67: if_icmpge -> 768
    //   70: aload_1
    //   71: iload_2
    //   72: iinc #2, 1
    //   75: baload
    //   76: sipush #255
    //   79: iand
    //   80: istore #7
    //   82: aload #4
    //   84: iload #7
    //   86: aload_0
    //   87: getfield C : I
    //   90: iand
    //   91: iaload
    //   92: istore #6
    //   94: iload #7
    //   96: aload_0
    //   97: getfield D : I
    //   100: ishr
    //   101: istore #7
    //   103: iload #7
    //   105: dup
    //   106: iconst_1
    //   107: isub
    //   108: istore #7
    //   110: iflt -> 64
    //   113: getstatic d.a : [I
    //   116: iload #5
    //   118: iinc #5, 1
    //   121: iload #6
    //   123: iastore
    //   124: goto -> 103
    //   127: aload_0
    //   128: getfield b : S
    //   131: sipush #10225
    //   134: if_icmpne -> 222
    //   137: iload #5
    //   139: iload_3
    //   140: if_icmpge -> 768
    //   143: aload_1
    //   144: iload_2
    //   145: iinc #2, 1
    //   148: baload
    //   149: sipush #255
    //   152: iand
    //   153: dup
    //   154: istore #7
    //   156: bipush #127
    //   158: if_icmple -> 205
    //   161: aload_1
    //   162: iload_2
    //   163: iinc #2, 1
    //   166: baload
    //   167: sipush #255
    //   170: iand
    //   171: istore_0
    //   172: aload #4
    //   174: iload_0
    //   175: iaload
    //   176: istore #6
    //   178: iinc #7, -128
    //   181: iload #7
    //   183: dup
    //   184: iconst_1
    //   185: isub
    //   186: istore #7
    //   188: ifle -> 137
    //   191: getstatic d.a : [I
    //   194: iload #5
    //   196: iinc #5, 1
    //   199: iload #6
    //   201: iastore
    //   202: goto -> 181
    //   205: getstatic d.a : [I
    //   208: iload #5
    //   210: iinc #5, 1
    //   213: aload #4
    //   215: iload #7
    //   217: iaload
    //   218: iastore
    //   219: goto -> 137
    //   222: aload_0
    //   223: getfield b : S
    //   226: sipush #22258
    //   229: if_icmpne -> 335
    //   232: iinc #2, -1
    //   235: iinc #5, -1
    //   238: iinc #3, -1
    //   241: iload #5
    //   243: iload_3
    //   244: if_icmpge -> 768
    //   247: aload_1
    //   248: iinc #2, 1
    //   251: iload_2
    //   252: baload
    //   253: dup
    //   254: istore #7
    //   256: ifge -> 298
    //   259: wide iinc #7 128
    //   265: getstatic d.a : [I
    //   268: iinc #5, 1
    //   271: iload #5
    //   273: aload #4
    //   275: aload_1
    //   276: iinc #2, 1
    //   279: iload_2
    //   280: baload
    //   281: sipush #255
    //   284: iand
    //   285: iaload
    //   286: iastore
    //   287: iinc #7, -1
    //   290: iload #7
    //   292: ifgt -> 265
    //   295: goto -> 241
    //   298: aload #4
    //   300: aload_1
    //   301: iinc #2, 1
    //   304: iload_2
    //   305: baload
    //   306: sipush #255
    //   309: iand
    //   310: iaload
    //   311: istore #6
    //   313: getstatic d.a : [I
    //   316: iinc #5, 1
    //   319: iload #5
    //   321: iload #6
    //   323: iastore
    //   324: iinc #7, -1
    //   327: iload #7
    //   329: ifgt -> 313
    //   332: goto -> 241
    //   335: aload_0
    //   336: getfield b : S
    //   339: sipush #5632
    //   342: if_icmpne -> 417
    //   345: iload_3
    //   346: iload_3
    //   347: iconst_1
    //   348: iand
    //   349: ifne -> 356
    //   352: iconst_0
    //   353: goto -> 357
    //   356: iconst_2
    //   357: iadd
    //   358: dup
    //   359: istore_3
    //   360: iconst_1
    //   361: ishr
    //   362: istore_3
    //   363: iinc #3, -1
    //   366: iload_3
    //   367: iflt -> 768
    //   370: aload_1
    //   371: iload_2
    //   372: iinc #2, 1
    //   375: baload
    //   376: istore #7
    //   378: getstatic d.a : [I
    //   381: iload #5
    //   383: iinc #5, 1
    //   386: aload #4
    //   388: iload #7
    //   390: iconst_4
    //   391: ishr
    //   392: bipush #15
    //   394: iand
    //   395: iaload
    //   396: iastore
    //   397: getstatic d.a : [I
    //   400: iload #5
    //   402: iinc #5, 1
    //   405: aload #4
    //   407: iload #7
    //   409: bipush #15
    //   411: iand
    //   412: iaload
    //   413: iastore
    //   414: goto -> 363
    //   417: aload_0
    //   418: getfield b : S
    //   421: sipush #1024
    //   424: if_icmpne -> 534
    //   427: iload_3
    //   428: iload_3
    //   429: iconst_3
    //   430: iand
    //   431: ifne -> 438
    //   434: iconst_0
    //   435: goto -> 439
    //   438: iconst_4
    //   439: iadd
    //   440: dup
    //   441: istore_3
    //   442: iconst_2
    //   443: ishr
    //   444: istore_3
    //   445: iinc #3, -1
    //   448: iload_3
    //   449: iflt -> 768
    //   452: aload_1
    //   453: iload_2
    //   454: iinc #2, 1
    //   457: baload
    //   458: istore #7
    //   460: getstatic d.a : [I
    //   463: iload #5
    //   465: iinc #5, 1
    //   468: aload #4
    //   470: iload #7
    //   472: bipush #6
    //   474: ishr
    //   475: iconst_3
    //   476: iand
    //   477: iaload
    //   478: iastore
    //   479: getstatic d.a : [I
    //   482: iload #5
    //   484: iinc #5, 1
    //   487: aload #4
    //   489: iload #7
    //   491: iconst_4
    //   492: ishr
    //   493: iconst_3
    //   494: iand
    //   495: iaload
    //   496: iastore
    //   497: getstatic d.a : [I
    //   500: iload #5
    //   502: iinc #5, 1
    //   505: aload #4
    //   507: iload #7
    //   509: iconst_2
    //   510: ishr
    //   511: iconst_3
    //   512: iand
    //   513: iaload
    //   514: iastore
    //   515: getstatic d.a : [I
    //   518: iload #5
    //   520: iinc #5, 1
    //   523: aload #4
    //   525: iload #7
    //   527: iconst_3
    //   528: iand
    //   529: iaload
    //   530: iastore
    //   531: goto -> 445
    //   534: aload_0
    //   535: getfield b : S
    //   538: sipush #512
    //   541: if_icmpne -> 726
    //   544: iload_3
    //   545: iload_3
    //   546: bipush #7
    //   548: iand
    //   549: ifne -> 556
    //   552: iconst_0
    //   553: goto -> 558
    //   556: bipush #8
    //   558: iadd
    //   559: dup
    //   560: istore_3
    //   561: iconst_3
    //   562: ishr
    //   563: istore_3
    //   564: iinc #3, -1
    //   567: iload_3
    //   568: iflt -> 768
    //   571: aload_1
    //   572: iload_2
    //   573: iinc #2, 1
    //   576: baload
    //   577: istore #7
    //   579: getstatic d.a : [I
    //   582: iload #5
    //   584: iinc #5, 1
    //   587: aload #4
    //   589: iload #7
    //   591: bipush #7
    //   593: ishr
    //   594: iconst_1
    //   595: iand
    //   596: iaload
    //   597: iastore
    //   598: getstatic d.a : [I
    //   601: iload #5
    //   603: iinc #5, 1
    //   606: aload #4
    //   608: iload #7
    //   610: bipush #6
    //   612: ishr
    //   613: iconst_1
    //   614: iand
    //   615: iaload
    //   616: iastore
    //   617: getstatic d.a : [I
    //   620: iload #5
    //   622: iinc #5, 1
    //   625: aload #4
    //   627: iload #7
    //   629: iconst_5
    //   630: ishr
    //   631: iconst_1
    //   632: iand
    //   633: iaload
    //   634: iastore
    //   635: getstatic d.a : [I
    //   638: iload #5
    //   640: iinc #5, 1
    //   643: aload #4
    //   645: iload #7
    //   647: iconst_4
    //   648: ishr
    //   649: iconst_1
    //   650: iand
    //   651: iaload
    //   652: iastore
    //   653: getstatic d.a : [I
    //   656: iload #5
    //   658: iinc #5, 1
    //   661: aload #4
    //   663: iload #7
    //   665: iconst_3
    //   666: ishr
    //   667: iconst_1
    //   668: iand
    //   669: iaload
    //   670: iastore
    //   671: getstatic d.a : [I
    //   674: iload #5
    //   676: iinc #5, 1
    //   679: aload #4
    //   681: iload #7
    //   683: iconst_2
    //   684: ishr
    //   685: iconst_1
    //   686: iand
    //   687: iaload
    //   688: iastore
    //   689: getstatic d.a : [I
    //   692: iload #5
    //   694: iinc #5, 1
    //   697: aload #4
    //   699: iload #7
    //   701: iconst_1
    //   702: ishr
    //   703: iconst_1
    //   704: iand
    //   705: iaload
    //   706: iastore
    //   707: getstatic d.a : [I
    //   710: iload #5
    //   712: iinc #5, 1
    //   715: aload #4
    //   717: iload #7
    //   719: iconst_1
    //   720: iand
    //   721: iaload
    //   722: iastore
    //   723: goto -> 564
    //   726: aload_0
    //   727: getfield b : S
    //   730: sipush #22018
    //   733: if_icmpne -> 768
    //   736: iinc #3, -1
    //   739: iload_3
    //   740: iflt -> 768
    //   743: getstatic d.a : [I
    //   746: iload #5
    //   748: iinc #5, 1
    //   751: aload #4
    //   753: aload_1
    //   754: iload_2
    //   755: iinc #2, 1
    //   758: baload
    //   759: sipush #255
    //   762: iand
    //   763: iaload
    //   764: iastore
    //   765: goto -> 736
    //   768: iconst_1
    //   769: ireturn
  }
  
  public final void a(short[] paramArrayOfshort) {
    this.a = paramArrayOfshort[0];
    this.c = new short[this.a][];
    short s1 = 1;
    short s2;
    for (s2 = 0; s2 < this.a; s2++) {
      this.c[s2] = new short[2];
      this.c[s2][0] = paramArrayOfshort[s1++];
      this.c[s2][1] = paramArrayOfshort[s1++];
    } 
    s2 = s1;
    while (s2 < paramArrayOfshort.length) {
      s1 = paramArrayOfshort[s2++];
      short s;
      short[] arrayOfShort;
      (arrayOfShort = new short[((s = paramArrayOfshort[s2++]) << 1) + 2])[0] = this.c[s1][0];
      arrayOfShort[1] = this.c[s1][1];
      for (byte b = 0; b < s; b++) {
        arrayOfShort[(b << 1) + 2] = paramArrayOfshort[s2++];
        arrayOfShort[(b << 1) + 3] = paramArrayOfshort[s2++];
      } 
      this.c[s1] = arrayOfShort;
    } 
    this = this;
    int i = 0;
    this.p = -g(0, 0);
    i = g(0, 1);
    this.l = this.p + i;
    d d1;
    (d1 = this).m = d1.g(0, 2) - d1.g(0, 1);
    (d1 = this).n = d1.f(d1.n(32), 0);
  }
  
  private int n(int paramInt) {
    if (this.c == null)
      return 0; 
    int i = paramInt % this.a;
    if (this.c[i][0] == paramInt)
      return this.c[i][1]; 
    byte b = 2;
    int j = (this.c[i]).length;
    while (b < j && this.c[i][b] != paramInt)
      b += 2; 
    return (b >= j) ? 1 : this.c[i][b + 1];
  }
  
  final int f() {
    return this.m;
  }
  
  public final void e(int paramInt) {
    this.m = paramInt;
  }
  
  final int g() {
    return this.l;
  }
  
  final int h() {
    return this.l;
  }
  
  final int k(int paramInt) {
    d d1;
    return paramInt * (d1 = this).l + (paramInt - 1) * (d1 = this).m;
  }
  
  public final short[] a(String paramString, int paramInt1, int paramInt2) {
    boolean bool1 = false;
    paramInt1 = paramInt1;
    paramString = paramString;
    d d1 = this;
    if (c == null)
      c = new short[400]; 
    paramInt2 = paramString.length();
    short s1 = 0;
    short s2 = 1;
    short s3 = 0;
    int[] arrayOfInt1 = this.h;
    short[] arrayOfShort1 = this.g;
    int i = this.A;
    boolean bool2 = false;
    short s4 = 0;
    int[] arrayOfInt2 = this.h;
    short[] arrayOfShort2 = this.g;
    int j = this.A;
    int k = 0;
    k = (k = (k = j & 0xFFF) | ((arrayOfInt2 != null) ? 4096 : 0)) | ((arrayOfShort2 != null) ? 8192 : 0);
    for (short s5 = 0; s5 < paramInt2; s5++) {
      short s;
      boolean bool;
      int m;
      if ((m = paramString.charAt(s5)) == ' ') {
        d d3;
        s1 = (short)(s1 + (short)(d3 = this).n);
        s3 = (short)s5;
        arrayOfInt1 = arrayOfInt2;
        bool2 = true;
        s4 = 0;
        arrayOfShort1 = arrayOfShort2;
        i = j;
        if (s1 > paramInt1) {
          bool2 = false;
          for (m = s3; m >= 0 && paramString.charAt(m) == ' '; m--)
            s1 = (short)(s1 - (short)(d3 = this).n); 
          while (s3 < paramInt2 && paramString.charAt(s3) == ' ')
            s3 = (short)(s3 + 1); 
          s5 = s3 = (short)(s3 - 1);
          arrayOfInt2 = arrayOfInt1;
          s2 = (short)(s2 + 1);
          c[s2] = (short)(s3 + 1);
          s2 = (short)(s2 + 1);
          c[s2] = (short)s1;
          s2 = (short)(s2 + 1);
          c[s2] = (short)k;
          arrayOfShort2 = arrayOfShort1;
          j = i;
          k = (k = (k = i & 0xFFF) | ((arrayOfInt1 != null) ? 4096 : 0)) | ((arrayOfShort1 != null) ? 8192 : 0);
          s1 = 0;
        } 
        continue;
      } 
      if (m == 92) {
        if ((m = paramString.charAt(++s5)) == 94) {
          s = (arrayOfInt2 == null) ? 1 : 0;
        } else if (m == 95) {
          bool = (arrayOfShort2 == null) ? true : false;
        } else {
          m &= 0xFF;
          m -= 48;
          if (m < this.c)
            j = m; 
        } 
        continue;
      } 
      if (m == 10) {
        s2 = (short)(s2 + 1);
        c[s2] = (short)s5;
        s2 = (short)(s2 + 1);
        c[s2] = s1;
        s1 = 0;
        s4 = 0;
        s2 = (short)(s2 + 1);
        c[s2] = (short)k;
        k = (k = (k = j & 0xFFF) | (s ? 4096 : 0)) | (bool ? 8192 : 0);
        continue;
      } 
      if (m < 32) {
        if (m == 1) {
          s5++;
          continue;
        } 
        if (m == 2) {
          m = paramString.charAt(++s5);
        } else {
          continue;
        } 
      } else {
        m = n(m);
      } 
      if (m > c())
        m = 0; 
      m = m;
      d d2 = this;
      m = (d2 = this).f(m, 0);
      if (s)
        m++; 
      s4 = (short)(s4 + (short)m);
      if ((s1 = (short)(s1 + (short)m)) > paramInt1 && bool2) {
        bool2 = false;
        for (s = s3; s >= 0 && paramString.charAt(s) == ' '; s--)
          s1 = (short)(s1 - (short)(d2 = this).n); 
        s2 = (short)(s2 + 1);
        c[s2] = (short)(s3 + 1);
        s2 = (short)(s2 + 1);
        c[s2] = (short)(s1 - s4);
        s2 = (short)(s2 + 1);
        c[s2] = (short)k;
        short[] arrayOfShort = arrayOfShort1;
        j = i;
        k = (k = (k = i & 0xFFF) | ((arrayOfInt1 != null) ? 4096 : 0)) | ((arrayOfShort1 != null) ? 8192 : 0);
        s1 = 0;
        s5 = s3;
        int[] arrayOfInt = arrayOfInt1;
      } 
      continue;
    } 
    s2 = (short)(s2 + 1);
    c[s2] = (short)paramInt2;
    s2 = (short)(s2 + 1);
    c[s2] = s1;
    s2 = (short)(s2 + 1);
    c[s2] = (short)k;
    c[0] = (short)(s2 / 3);
    return c;
  }
  
  public final void a(Graphics paramGraphics, String paramString, short[] paramArrayOfshort, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5) {
    a(paramGraphics, paramString, paramArrayOfshort, paramInt1, paramInt2, paramInt3, paramInt4, paramInt5, -1);
  }
  
  public final void a(Graphics paramGraphics, String paramString, short[] paramArrayOfshort, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5, int paramInt6) {
    short s = paramArrayOfshort[0];
    d d1;
    int[] arrayOfInt1 = (d1 = this).l;
    if (paramInt4 == -1)
      paramInt4 = s; 
    if (paramInt3 + paramInt4 > s)
      paramInt4 = s - paramInt3; 
    int i = (d1 = this).m + arrayOfInt1;
    if ((paramInt5 & 0x20) != 0) {
      paramInt2 -= i * (paramInt4 - 1);
    } else if ((paramInt5 & 0x2) != 0) {
      paramInt2 -= i * (paramInt4 - 1) >> 1;
    } 
    i = this.A;
    int[] arrayOfInt2 = this.h;
    short[] arrayOfShort = this.g;
    if (paramInt6 >= 0)
      t = (t = (paramInt3 > 0) ? paramArrayOfshort[(paramInt3 - 1) * 3 + 1] : 0) + paramInt6; 
    paramInt6 = 0;
    paramInt3 = paramInt3;
    while (paramInt3 < s && paramInt6 <= paramInt4 - 1) {
      r = (paramInt3 > 0) ? paramArrayOfshort[(paramInt3 - 1) * 3 + 1] : 0;
      s = paramArrayOfshort[paramInt3 * 3 + 1];
      if (r < paramString.length() && paramString.charAt(r) == '\n')
        r++; 
      int j = paramInt1;
      int k = paramInt2 + paramInt6 * i;
      if ((paramInt5 & 0x2B) != 0) {
        int m;
        if ((paramInt5 & 0x8) != 0) {
          j = paramInt1 - paramArrayOfshort[(paramInt3 + 1) * 3 - 1];
        } else if ((paramInt5 & 0x1) != 0) {
          j = paramInt1 - (paramArrayOfshort[(paramInt3 + 1) * 3 - 1] >> 1);
        } 
        if ((paramInt5 & 0x20) != 0) {
          d d2;
          m = k - (d2 = this).l;
        } else if ((paramInt5 & 0x2) != 0) {
          d d2;
          k = m - ((d2 = this).l >> 1);
        } 
      } 
      short s1 = paramArrayOfshort[(paramInt3 + 1) * 3];
      this.h = ((s1 & 0x1000) != 0) ? 1 : 0;
      this.g = ((s1 & 0x2000) != 0) ? 1 : 0;
      f(s1 & 0xFFF);
      a(paramGraphics, paramString, j, k, 0, false);
      paramInt3++;
      paramInt6++;
    } 
    r = -1;
    s = -1;
    t = -1;
    this.A = i;
    this.h = arrayOfInt2;
    this.g = arrayOfShort;
  }
  
  public final void a(Graphics paramGraphics, String paramString, int paramInt1, int paramInt2, int paramInt3) {
    a(paramGraphics, paramString, paramInt1, paramInt2, paramInt3, true);
  }
  
  private void a(Graphics paramGraphics, String paramString, int paramInt1, int paramInt2, int paramInt3, boolean paramBoolean) {
    // Byte code:
    //   0: aload_0
    //   1: aload_1
    //   2: aload_2
    //   3: aconst_null
    //   4: iload_3
    //   5: iload #4
    //   7: iload #5
    //   9: iload #6
    //   11: iconst_1
    //   12: istore_0
    //   13: istore #6
    //   15: istore #5
    //   17: istore #4
    //   19: istore_3
    //   20: astore_0
    //   21: astore_2
    //   22: astore_1
    //   23: astore_0
    //   24: aload_2
    //   25: ifnull -> 1124
    //   28: iload #4
    //   30: aload_0
    //   31: getfield p : I
    //   34: iadd
    //   35: istore #4
    //   37: aload_2
    //   38: ifnull -> 45
    //   41: iconst_1
    //   42: goto -> 46
    //   45: iconst_0
    //   46: istore #7
    //   48: aload_0
    //   49: aload_2
    //   50: aconst_null
    //   51: astore #10
    //   53: astore #9
    //   55: astore #8
    //   57: aload #9
    //   59: ifnonnull -> 67
    //   62: aload #10
    //   64: ifnull -> 468
    //   67: iconst_0
    //   68: putstatic d.j : I
    //   71: aload #8
    //   73: dup
    //   74: astore #16
    //   76: getfield l : I
    //   79: putstatic d.k : I
    //   82: iconst_0
    //   83: istore #11
    //   85: aload #9
    //   87: ifnull -> 94
    //   90: iconst_1
    //   91: goto -> 95
    //   94: iconst_0
    //   95: istore #12
    //   97: getstatic d.r : I
    //   100: iflt -> 109
    //   103: getstatic d.r : I
    //   106: goto -> 110
    //   109: iconst_0
    //   110: istore #13
    //   112: iload #12
    //   114: ifeq -> 139
    //   117: getstatic d.s : I
    //   120: iflt -> 129
    //   123: getstatic d.s : I
    //   126: goto -> 134
    //   129: aload #9
    //   131: invokevirtual length : ()I
    //   134: istore #14
    //   136: goto -> 156
    //   139: getstatic d.s : I
    //   142: iflt -> 151
    //   145: getstatic d.s : I
    //   148: goto -> 154
    //   151: aload #10
    //   153: arraylength
    //   154: istore #14
    //   156: aload #8
    //   158: getfield h : Z
    //   161: istore #15
    //   163: iload #13
    //   165: istore #13
    //   167: iload #13
    //   169: iload #14
    //   171: if_icmpge -> 439
    //   174: iload #12
    //   176: ifeq -> 189
    //   179: aload #9
    //   181: iload #13
    //   183: invokevirtual charAt : (I)C
    //   186: goto -> 194
    //   189: aload #10
    //   191: iload #13
    //   193: caload
    //   194: dup
    //   195: istore #16
    //   197: bipush #92
    //   199: if_icmpne -> 245
    //   202: iinc #13, 1
    //   205: iload #12
    //   207: ifeq -> 220
    //   210: aload #9
    //   212: iload #13
    //   214: invokevirtual charAt : (I)C
    //   217: goto -> 225
    //   220: aload #10
    //   222: iload #13
    //   224: caload
    //   225: bipush #94
    //   227: if_icmpne -> 433
    //   230: iload #15
    //   232: ifne -> 239
    //   235: iconst_1
    //   236: goto -> 240
    //   239: iconst_0
    //   240: istore #15
    //   242: goto -> 433
    //   245: iload #16
    //   247: bipush #32
    //   249: if_icmple -> 262
    //   252: aload #8
    //   254: iload #16
    //   256: invokespecial n : (I)I
    //   259: goto -> 399
    //   262: iload #16
    //   264: bipush #32
    //   266: if_icmpne -> 285
    //   269: iload #11
    //   271: aload #8
    //   273: dup
    //   274: astore #16
    //   276: getfield n : I
    //   279: iadd
    //   280: istore #11
    //   282: goto -> 433
    //   285: iload #16
    //   287: bipush #32
    //   289: if_icmpne -> 308
    //   292: iload #11
    //   294: aload #8
    //   296: dup
    //   297: astore #16
    //   299: getfield n : I
    //   302: iadd
    //   303: istore #11
    //   305: goto -> 433
    //   308: iload #16
    //   310: bipush #10
    //   312: if_icmpne -> 358
    //   315: iload #11
    //   317: getstatic d.j : I
    //   320: if_icmple -> 328
    //   323: iload #11
    //   325: putstatic d.j : I
    //   328: iconst_0
    //   329: istore #11
    //   331: getstatic d.k : I
    //   334: aload #8
    //   336: dup
    //   337: astore #16
    //   339: getfield m : I
    //   342: aload #8
    //   344: dup
    //   345: astore #16
    //   347: getfield l : I
    //   350: iadd
    //   351: iadd
    //   352: putstatic d.k : I
    //   355: goto -> 433
    //   358: iload #16
    //   360: iconst_1
    //   361: if_icmpne -> 370
    //   364: iinc #13, 1
    //   367: goto -> 433
    //   370: iload #16
    //   372: iconst_2
    //   373: if_icmpne -> 433
    //   376: iinc #13, 1
    //   379: iload #12
    //   381: ifeq -> 394
    //   384: aload #9
    //   386: iload #13
    //   388: invokevirtual charAt : (I)C
    //   391: goto -> 399
    //   394: aload #10
    //   396: iload #13
    //   398: caload
    //   399: istore #16
    //   401: iload #11
    //   403: aload #8
    //   405: iload #16
    //   407: istore #17
    //   409: dup
    //   410: astore #16
    //   412: iload #17
    //   414: iconst_0
    //   415: invokevirtual f : (II)I
    //   418: aload #8
    //   420: astore #16
    //   422: iadd
    //   423: istore #11
    //   425: iload #15
    //   427: ifeq -> 433
    //   430: iinc #11, 1
    //   433: iinc #13, 1
    //   436: goto -> 167
    //   439: iload #11
    //   441: getstatic d.j : I
    //   444: if_icmple -> 452
    //   447: iload #11
    //   449: putstatic d.j : I
    //   452: getstatic d.j : I
    //   455: ifle -> 468
    //   458: getstatic d.j : I
    //   461: aload #8
    //   463: astore #16
    //   465: putstatic d.j : I
    //   468: iload #5
    //   470: bipush #43
    //   472: iand
    //   473: ifeq -> 544
    //   476: iload #5
    //   478: bipush #8
    //   480: iand
    //   481: ifeq -> 493
    //   484: iload_3
    //   485: getstatic d.j : I
    //   488: isub
    //   489: istore_3
    //   490: goto -> 508
    //   493: iload #5
    //   495: iconst_1
    //   496: iand
    //   497: ifeq -> 508
    //   500: iload_3
    //   501: getstatic d.j : I
    //   504: iconst_1
    //   505: ishr
    //   506: isub
    //   507: istore_3
    //   508: iload #5
    //   510: bipush #32
    //   512: iand
    //   513: ifeq -> 527
    //   516: iload #4
    //   518: getstatic d.k : I
    //   521: isub
    //   522: istore #4
    //   524: goto -> 544
    //   527: iload #5
    //   529: iconst_2
    //   530: iand
    //   531: ifeq -> 544
    //   534: iload #4
    //   536: getstatic d.k : I
    //   539: iconst_1
    //   540: ishr
    //   541: isub
    //   542: istore #4
    //   544: iload_3
    //   545: istore #5
    //   547: iload #4
    //   549: istore #4
    //   551: iload #6
    //   553: ifeq -> 563
    //   556: aload_0
    //   557: getfield A : I
    //   560: putstatic d.i : I
    //   563: getstatic d.r : I
    //   566: iflt -> 575
    //   569: getstatic d.r : I
    //   572: goto -> 576
    //   575: iconst_0
    //   576: istore #8
    //   578: iload #7
    //   580: ifeq -> 604
    //   583: getstatic d.s : I
    //   586: iflt -> 595
    //   589: getstatic d.s : I
    //   592: goto -> 599
    //   595: aload_2
    //   596: invokevirtual length : ()I
    //   599: istore #10
    //   601: goto -> 620
    //   604: getstatic d.s : I
    //   607: iflt -> 616
    //   610: getstatic d.s : I
    //   613: goto -> 618
    //   616: aconst_null
    //   617: arraylength
    //   618: istore #10
    //   620: getstatic d.t : I
    //   623: iflt -> 639
    //   626: iload #10
    //   628: getstatic d.t : I
    //   631: if_icmple -> 639
    //   634: getstatic d.t : I
    //   637: istore #10
    //   639: iload #8
    //   641: istore #11
    //   643: iload #11
    //   645: iload #10
    //   647: if_icmpge -> 1112
    //   650: iload #7
    //   652: ifeq -> 664
    //   655: aload_2
    //   656: iload #11
    //   658: invokevirtual charAt : (I)C
    //   661: goto -> 668
    //   664: aconst_null
    //   665: iload #11
    //   667: caload
    //   668: dup
    //   669: istore #12
    //   671: bipush #92
    //   673: if_icmpne -> 770
    //   676: iinc #11, 1
    //   679: iload #7
    //   681: ifeq -> 693
    //   684: aload_2
    //   685: iload #11
    //   687: invokevirtual charAt : (I)C
    //   690: goto -> 697
    //   693: aconst_null
    //   694: iload #11
    //   696: caload
    //   697: dup
    //   698: istore #8
    //   700: bipush #95
    //   702: if_icmpne -> 724
    //   705: aload_0
    //   706: aload_0
    //   707: getfield g : Z
    //   710: ifne -> 717
    //   713: iconst_1
    //   714: goto -> 718
    //   717: iconst_0
    //   718: putfield g : Z
    //   721: goto -> 1106
    //   724: iload #8
    //   726: bipush #94
    //   728: if_icmpne -> 750
    //   731: aload_0
    //   732: aload_0
    //   733: getfield h : Z
    //   736: ifne -> 743
    //   739: iconst_1
    //   740: goto -> 744
    //   743: iconst_0
    //   744: putfield h : Z
    //   747: goto -> 1106
    //   750: iload #8
    //   752: sipush #255
    //   755: iand
    //   756: istore #12
    //   758: aload_0
    //   759: iload #12
    //   761: bipush #48
    //   763: isub
    //   764: invokevirtual f : (I)V
    //   767: goto -> 1106
    //   770: iload #12
    //   772: bipush #32
    //   774: if_icmple -> 786
    //   777: aload_0
    //   778: iload #12
    //   780: invokespecial n : (I)I
    //   783: goto -> 985
    //   786: iload #12
    //   788: bipush #32
    //   790: if_icmpne -> 864
    //   793: aload_0
    //   794: getfield g : Z
    //   797: ifeq -> 849
    //   800: aload_0
    //   801: bipush #95
    //   803: invokespecial n : (I)I
    //   806: istore #9
    //   808: iload #5
    //   810: aload_0
    //   811: dup
    //   812: astore #16
    //   814: getfield n : I
    //   817: aload_0
    //   818: iload #9
    //   820: istore #17
    //   822: dup
    //   823: astore #16
    //   825: iload #17
    //   827: iconst_0
    //   828: invokevirtual f : (II)I
    //   831: isub
    //   832: iconst_1
    //   833: ishr
    //   834: iadd
    //   835: istore #8
    //   837: aload_0
    //   838: aload_1
    //   839: iload #9
    //   841: iload #8
    //   843: iload #4
    //   845: iconst_0
    //   846: invokevirtual a : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   849: iload #5
    //   851: aload_0
    //   852: dup
    //   853: astore #16
    //   855: getfield n : I
    //   858: iadd
    //   859: istore #5
    //   861: goto -> 1106
    //   864: iload #12
    //   866: bipush #10
    //   868: if_icmpne -> 897
    //   871: iload_3
    //   872: istore #5
    //   874: iload #4
    //   876: aload_0
    //   877: dup
    //   878: astore #16
    //   880: getfield m : I
    //   883: aload_0
    //   884: dup
    //   885: astore #16
    //   887: getfield l : I
    //   890: iadd
    //   891: iadd
    //   892: istore #4
    //   894: goto -> 1106
    //   897: iload #12
    //   899: iconst_1
    //   900: if_icmpne -> 958
    //   903: iinc #11, 1
    //   906: iload #7
    //   908: ifeq -> 920
    //   911: aload_2
    //   912: iload #11
    //   914: invokevirtual charAt : (I)C
    //   917: goto -> 924
    //   920: aconst_null
    //   921: iload #11
    //   923: caload
    //   924: dup
    //   925: istore #8
    //   927: aload_0
    //   928: getfield c : I
    //   931: if_icmpge -> 940
    //   934: aload_0
    //   935: iload #8
    //   937: invokevirtual f : (I)V
    //   940: iload #8
    //   942: sipush #255
    //   945: if_icmpne -> 1106
    //   948: aload_0
    //   949: getstatic d.i : I
    //   952: putfield A : I
    //   955: goto -> 1106
    //   958: iload #12
    //   960: iconst_2
    //   961: if_icmpne -> 1106
    //   964: iinc #11, 1
    //   967: iload #7
    //   969: ifeq -> 981
    //   972: aload_2
    //   973: iload #11
    //   975: invokevirtual charAt : (I)C
    //   978: goto -> 985
    //   981: aconst_null
    //   982: iload #11
    //   984: caload
    //   985: istore #12
    //   987: aload_0
    //   988: aload_1
    //   989: iload #12
    //   991: iload #5
    //   993: iload #4
    //   995: iconst_0
    //   996: invokevirtual a : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   999: aload_0
    //   1000: getfield g : Z
    //   1003: ifeq -> 1062
    //   1006: aload_0
    //   1007: bipush #95
    //   1009: invokespecial n : (I)I
    //   1012: istore #9
    //   1014: iload #5
    //   1016: aload_0
    //   1017: iload #12
    //   1019: istore #17
    //   1021: dup
    //   1022: astore #16
    //   1024: iload #17
    //   1026: iconst_0
    //   1027: invokevirtual f : (II)I
    //   1030: aload_0
    //   1031: iload #9
    //   1033: istore #17
    //   1035: dup
    //   1036: astore #16
    //   1038: iload #17
    //   1040: iconst_0
    //   1041: invokevirtual f : (II)I
    //   1044: isub
    //   1045: iconst_1
    //   1046: ishr
    //   1047: iadd
    //   1048: istore #8
    //   1050: aload_0
    //   1051: aload_1
    //   1052: iload #9
    //   1054: iload #8
    //   1056: iload #4
    //   1058: iconst_0
    //   1059: invokevirtual a : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   1062: aload_0
    //   1063: getfield h : Z
    //   1066: ifeq -> 1084
    //   1069: iinc #5, 1
    //   1072: aload_0
    //   1073: aload_1
    //   1074: iload #12
    //   1076: iload #5
    //   1078: iload #4
    //   1080: iconst_0
    //   1081: invokevirtual a : (Ljavax/microedition/lcdui/Graphics;IIII)V
    //   1084: iload #5
    //   1086: aload_0
    //   1087: iload #12
    //   1089: istore #17
    //   1091: dup
    //   1092: astore #16
    //   1094: iload #17
    //   1096: iconst_0
    //   1097: invokevirtual f : (II)I
    //   1100: aload_0
    //   1101: astore #16
    //   1103: iadd
    //   1104: istore #5
    //   1106: iinc #11, 1
    //   1109: goto -> 643
    //   1112: iload #6
    //   1114: ifeq -> 1124
    //   1117: aload_0
    //   1118: getstatic d.i : I
    //   1121: putfield A : I
    //   1124: return
  }
  
  public final void f(int paramInt) {
    if (paramInt < this.c && paramInt >= 0) {
      this.A = paramInt;
      return;
    } 
  }
  
  final int i() {
    return this.A;
  }
  
  public final void c(int paramInt1, int paramInt2) {
    System.arraycopy(this.a[paramInt1], 0, this.a[paramInt2], 0, (this.a[paramInt1]).length);
  }
  
  private static int a(byte[] paramArrayOfbyte, int paramInt1, short[] paramArrayOfshort, int paramInt2, int paramInt3, boolean paramBoolean) {
    for (paramInt2 = 0; paramInt2 < paramInt3; paramInt2++)
      paramArrayOfshort[paramInt2] = paramBoolean ? (short)paramArrayOfbyte[paramInt1++] : (short)((paramArrayOfbyte[paramInt1++] & 0xFF) + ((paramArrayOfbyte[paramInt1++] & 0xFF) << 8)); 
    return paramInt1;
  }
  
  static final int[] a(int[] paramArrayOfint, int paramInt1, int paramInt2, int paramInt3) {
    int k;
    int m;
    paramArrayOfint = null;
    paramInt3 = paramInt3;
    paramInt2 = paramInt2;
    paramInt1 = paramInt1;
    paramArrayOfint = paramArrayOfint;
    if ((paramInt3 & 0x7) == 0)
      return paramArrayOfint; 
    int[] arrayOfInt = a(paramArrayOfint, paramInt1, paramInt2);
    int i = 0;
    int j = 0;
    switch (paramInt3 & 0x7) {
      case 1:
        i = paramInt1 * paramInt2;
        j = paramInt1 * (paramInt2 - 1);
        k = paramInt2;
        while (--k >= 0) {
          paramInt3 = paramInt1;
          while (--paramInt3 >= 0)
            arrayOfInt[--i] = paramArrayOfint[j++]; 
          j -= paramInt1 << 1;
        } 
        break;
      case 2:
        i = (paramInt2 - 1) * paramInt1;
        k = paramInt2;
        while (--k >= 0) {
          System.arraycopy(paramArrayOfint, j, arrayOfInt, i, paramInt1);
          i -= paramInt1;
          j += paramInt1;
        } 
        break;
      case 3:
        j = paramInt1 * paramInt2 - 1;
        while (j >= 0)
          arrayOfInt[i++] = paramArrayOfint[j--]; 
        break;
      case 4:
        i = paramInt1 * paramInt2;
        k = paramInt2;
        while (--k >= 0) {
          j = k;
          paramInt3 = paramInt1;
          while (--paramInt3 >= 0) {
            arrayOfInt[--i] = paramArrayOfint[j];
            j += paramInt2;
          } 
        } 
        break;
      case 5:
        i = paramInt1 * paramInt2;
        k = paramInt2;
        while (--k >= 0) {
          j = paramInt2 - 1 - k;
          paramInt3 = paramInt1;
          while (--paramInt3 >= 0) {
            arrayOfInt[--i] = paramArrayOfint[j];
            j += paramInt2;
          } 
        } 
        break;
      case 6:
        m = (i = paramInt1 * paramInt2) - 1;
        k = paramInt2;
        while (--k >= 0) {
          j = m--;
          paramInt3 = paramInt1;
          while (--paramInt3 >= 0) {
            arrayOfInt[--i] = paramArrayOfint[j];
            j -= paramInt2;
          } 
        } 
        break;
      case 7:
        m = (i = paramInt1 * paramInt2) - paramInt2;
        k = paramInt2;
        while (--k >= 0) {
          j = m++;
          paramInt3 = paramInt1;
          while (--paramInt3 >= 0) {
            arrayOfInt[--i] = paramArrayOfint[j];
            j -= paramInt2;
          } 
        } 
        break;
    } 
    return arrayOfInt;
  }
  
  static final int[] a(int[] paramArrayOfint, int paramInt1, int paramInt2) {
    int[] arrayOfInt = null;
    return arrayOfInt = a(paramArrayOfint);
  }
  
  public d() {
    this.f = false;
    this.o = false;
    this.g = false;
    this.h = false;
    this.m = null;
    this.q = -1;
    this.f = (short[])new int[4];
    this.I = -1;
  }
  
  static {
    (new byte[4])[0] = 73;
    (new byte[4])[1] = 69;
    (new byte[4])[2] = 78;
    (new byte[4])[3] = 68;
    (new byte[5])[0] = 8;
    (new byte[5])[1] = 6;
    (new byte[5])[2] = 0;
    (new byte[5])[3] = 0;
    (new byte[5])[4] = 0;
  }
}


/* Location:              /home/takurukagami/Downloads/ZombieInfection2_LG_GT500_EN_IGP_ATT_MRC_TS_128_GT505.jar!/d.class
 * Java compiler version: 1 (45.3)
 * JD-Core Version:       1.1.3
 */