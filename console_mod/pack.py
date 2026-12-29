import sys,os,gzip,hashlib
S,out,test=sys.argv[1],sys.argv[2],sys.argv[3]=='test'
H=S+'/helper/'; R=S+'/helper_src2/root'; A=S+'/x_acm/'; ents={}
def d(p,m=0o755): ents[p]=(0o040000|m,b'',0,0)
def f(p,c,m=0o755): ents[p]=(0o100000|m,c,0,0)
def l(p,t): ents[p]=(0o120777,t.encode(),0,0)
rd=lambda p:open(p,'rb').read()
for x in 'bin sbin lib dev proc sys tmp mnt mnt/root helper helper/mod helper/mod/etc helper/mod/etc/acm_module helper/mod/etc/init.d'.split(): d(x)
ents['dev/console']=(0o020600,b'',5,1); ents['dev/null']=(0o020666,b'',1,3)
f('bin/busybox',rd(R+'/bin/busybox')); l('bin/sh','busybox')
for x in ('ubiattach','ubidetach','ubinfo','mtdinfo'): f('bin/'+x,rd(R+'/usr/sbin/'+x))
f('lib/ld-2.23.so',rd(R+'/lib/ld-2.23.so')); f('lib/libc-2.23.so',rd(R+'/lib/libc-2.23.so')); l('lib/ld-linux.so.3','ld-2.23.so'); l('lib/libc.so.6','libc-2.23.so')
lf=lambda p: rd(p).replace(b'\r\n',b'\n')
f('init',lf(H+'init'))
for x in ('usb_up','status','console_mod'): f('helper/'+x,lf(H+x))
for x in ('u_serial.ko','usb_f_acm.ko'): f('helper/'+x,rd(A+'etc/acm_module/'+x),0o644)
for x in ('etc/acm_module/acm_gadget.sh','etc/acm_module/u_serial.ko','etc/acm_module/usb_f_acm.ko','etc/init.d/S30_usb_serial.sh','etc/inittab'): f('helper/mod/'+x,rd(A+x))
sha=lambda b:hashlib.sha256(b).hexdigest().encode()+b'\n'
f('helper/inittab.old.sha',sha(rd(S+'/scpi/inittab.scope')),0o644); f('helper/inittab.new.sha',sha(rd(A+'etc/inittab')),0o644)
if test:
    d('test'); f('test/run',lf(H+'testrun')); b=rd(sys.argv[4]); P=131072
    f('test/blocks',b''.join(b'%d\n'%i for i in range(len(b)//P-168) if b[(168+i)*P:(169+i)*P].strip(b'\xff')),0o644)
o=bytearray()
def add(n,mode,c,ma,mi,ino):
    n=n.encode()+b'\0'; o.extend(b'070701'+b''.join(b'%08X'%v for v in (ino,mode,0,0,1,0,len(c),0,0,ma,mi,len(n),0))+n); o.extend(b'\0'*(-len(o)%4)); o.extend(c); o.extend(b'\0'*(-len(o)%4))
for i,(n,(m,c,a,b_)) in enumerate(ents.items(),1): add(n,m,c,a,b_,i)
add('TRAILER!!!',0,b'',0,0,0); open(out,'wb').write(gzip.compress(bytes(o),9,mtime=0)); print(out,os.path.getsize(out),'entries',len(ents))
