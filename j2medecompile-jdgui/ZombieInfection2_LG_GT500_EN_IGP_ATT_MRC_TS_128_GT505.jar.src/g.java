public final class g extends e {
  private int f = -1;
  
  private int g = -1;
  
  int e = -1;
  
  boolean a = false;
  
  private int h = -1;
  
  final void b(int paramInt1, int paramInt2) {
    if (paramInt2 == 0)
      paramInt2 = 1; 
    this.a = false;
    this.h = -1;
    if (paramInt1 >= 0) {
      this.g = paramInt1;
      this.f = paramInt2;
    } 
    if (super.a != null)
      super.b(paramInt1, paramInt2); 
  }
  
  g(d paramd, int paramInt1, int paramInt2) {
    a(paramd);
    paramInt1 <<= 14;
    paramInt2 <<= 14;
    a(paramInt1, paramInt2);
  }
  
  g() {}
  
  final void a(d paramd) {
    super.a(paramd);
    if (paramd != null && this.g >= 0 && this.g < paramd.b())
      b(this.g, this.f); 
  }
  
  final boolean b() {
    return this.a;
  }
  
  final void a(int paramInt) {
    this.a = false;
    super.a(paramInt);
    if (a() >= 0 && (a() || (b() == 0 && this.d == true && this.h == d() - 1)))
      this.a = true; 
    this.h = b();
  }
  
  final void a() {
    // Byte code:
    //   0: getstatic k.j : I
    //   3: bipush #32
    //   5: iand
    //   6: ifeq -> 15
    //   9: aload_0
    //   10: invokestatic a : (Lg;)I
    //   13: pop
    //   14: return
    //   15: aload_0
    //   16: invokespecial a : ()V
    //   19: return
  }
}


/* Location:              /home/takurukagami/Downloads/ZombieInfection2_LG_GT500_EN_IGP_ATT_MRC_TS_128_GT505.jar!/g.class
 * Java compiler version: 1 (45.3)
 * JD-Core Version:       1.1.3
 */