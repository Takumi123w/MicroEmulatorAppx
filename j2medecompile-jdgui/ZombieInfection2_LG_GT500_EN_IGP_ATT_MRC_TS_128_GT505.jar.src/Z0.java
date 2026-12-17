import javax.microedition.midlet.MIDlet;

public class Z0 extends MIDlet {
  private static k a;
  
  static Z0 a;
  
  private boolean a = false;
  
  public void a() {
    if (this.a)
      return; 
    this.a = true;
    a = this;
  }
  
  public void startApp() {
    // Byte code:
    //   0: aload_0
    //   1: invokevirtual a : ()V
    //   4: getstatic Z0.a : Lk;
    //   7: ifnonnull -> 44
    //   10: new k
    //   13: dup
    //   14: aload_0
    //   15: aload_0
    //   16: invokestatic getDisplay : (Ljavax/microedition/midlet/MIDlet;)Ljavax/microedition/lcdui/Display;
    //   19: invokespecial <init> : (Ljava/lang/Object;Ljava/lang/Object;)V
    //   22: dup
    //   23: putstatic Z0.a : Lk;
    //   26: invokevirtual c : ()V
    //   29: getstatic Z0.a : LZ0;
    //   32: getstatic Z0.a : Lk;
    //   35: sipush #400
    //   38: sipush #240
    //   41: invokestatic a : (Ljavax/microedition/midlet/MIDlet;Ljavax/microedition/lcdui/Canvas;II)V
    //   44: getstatic Z0.a : Lk;
    //   47: invokevirtual d : ()V
    //   50: getstatic Z0.a : Lk;
    //   53: invokevirtual v : ()V
    //   56: return
  }
  
  public void pauseApp() {
    k.u();
  }
  
  public void destroyApp(boolean paramBoolean) {
    a = null;
    notifyDestroyed();
  }
}


/* Location:              /home/takurukagami/Downloads/ZombieInfection2_LG_GT500_EN_IGP_ATT_MRC_TS_128_GT505.jar!/Z0.class
 * Java compiler version: 1 (45.3)
 * JD-Core Version:       1.1.3
 */