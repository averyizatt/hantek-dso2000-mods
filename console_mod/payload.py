import sys,struct,zlib,time
S=sys.argv[1]; b=open(sys.argv[2],'rb').read(); T=S+'/trial/'
u=b[0xf00000:]; n=struct.unpack('>I',u[12:16])[0]; z=u[64:64+n]; assert zlib.crc32(z)==struct.unpack('>I',u[24:28])[0]
open(T+'scope-zImage','wb').write(z)
d=b[0xd00000:]; d=d[:struct.unpack('>I',d[4:8])[0]]; open(T+'scope.dtb','wb').write(d)
r=open(S+'/helper/helper.cpio.gz','rb').read()
def hdr(hc): return struct.pack('>7I4B32s',0x27051956,hc,0,len(r),0,0,zlib.crc32(r),5,2,3,0,b'hantek helper')   # os linux, arch arm, type ramdisk, comp none
h=hdr(zlib.crc32(hdr(0))); open(T+'helper.uboot','wb').write(h+r)
k=open(S+'/scpi/kernel.bin','rb').read()
A,D,R=0x80008000,0x80C00000,0x80D00000
print('zImage',hex(len(z)),'ends',hex(A+len(z)),'| unpacked kernel',hex(len(k)),'ends',hex(A+len(k)),'| dtb',hex(D),'-',hex(D+len(d)),'| ramdisk',hex(R),'-',hex(R+len(h+r)))
print('no overlap at load:',A+len(z)<=D and D+len(d)<=R, '| unpacked kernel below dtb:',A+len(k)<D,'spare KB',(D-A-len(k))//1024)
l=open(S+'/x_live/Hantek DSO2C10 Live Linux/rootfs.cpio.uboot','rb').read(); print('forum ramdisk header os/arch/type/comp',list(l[28:32]),'mine',list(h[28:32]),'load/entry',struct.unpack('>2I',l[16:24]))
