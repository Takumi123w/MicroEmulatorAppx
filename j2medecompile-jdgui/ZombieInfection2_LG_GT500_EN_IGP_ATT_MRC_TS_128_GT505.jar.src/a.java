public final class a extends d {
  int a;
  
  private short[] c;
  
  final void a(byte[] paramArrayOfbyte, int paramInt) {
    b(paramArrayOfbyte, 0);
    int i = (this = this).c();
    this.c = new short[i << 2];
    int[] arrayOfInt = new int[4];
    for (byte b = 0; b < i; b++) {
      b(arrayOfInt, b, 0, 0, 0);
      this.c[b << 2] = (short)arrayOfInt[0];
      this.c[(b << 2) + 1] = (short)arrayOfInt[1];
      this.c[(b << 2) + 2] = (short)arrayOfInt[2];
      this.c[(b << 2) + 3] = (short)arrayOfInt[3];
    } 
  }
  
  final void a(int[] paramArrayOfint, int paramInt1, int paramInt2, int paramInt3, int paramInt4, int paramInt5) {
    if (paramArrayOfint == null)
      paramArrayOfint = new int[4]; 
    a(paramArrayOfint, j(paramInt1, paramInt2), paramInt3 + b(paramInt1, paramInt2), paramInt4 + c(paramInt1, paramInt2), a(paramInt1, paramInt2, paramInt5));
  }
  
  final void a(int[] paramArrayOfint, int paramInt1, int paramInt2, int paramInt3, int paramInt4) {
    if (paramArrayOfint == null)
      paramArrayOfint = new int[4]; 
    short s2 = this.c[paramInt1 << 2];
    short s3 = this.c[(paramInt1 << 2) + 2];
    short s4 = this.c[(paramInt1 << 2) + 1];
    short s1 = this.c[(paramInt1 << 2) + 3];
    paramArrayOfint[0] = s2 + paramInt2;
    paramArrayOfint[2] = s3 + paramInt2;
    paramArrayOfint[1] = s4 + paramInt3;
    paramArrayOfint[3] = s1 + paramInt3;
    if ((paramInt4 & 0x1) != 0) {
      paramArrayOfint[0] = -s3 + paramInt2;
      paramArrayOfint[2] = -s2 + paramInt2;
    } 
    if ((paramInt4 & 0x2) != 0) {
      paramArrayOfint[1] = -s1 + paramInt3;
      paramArrayOfint[3] = -s4 + paramInt3;
    } 
  }
  
  final void a(int paramInt1, int paramInt2, int[] paramArrayOfint, int paramInt3) {
    b(paramInt1, paramInt2, paramArrayOfint, 0);
  }
}


/* Location:              /home/takurukagami/Downloads/ZombieInfection2_LG_GT500_EN_IGP_ATT_MRC_TS_128_GT505.jar!/a.class
 * Java compiler version: 1 (45.3)
 * JD-Core Version:       1.1.3
 */