import ctypes as c,sys
lib=c.CDLL('libLLVM.so.19.1')
p,s,i=c.c_void_p,c.c_char_p,c.c_int
def fn(name,restype,*types):
 f=getattr(lib,'LLVM'+name);f.restype=restype;f.argtypes=types;return f
for n in ('TargetInfo','Target','TargetMC','AsmParser','AsmPrinter'):fn('InitializeX86'+n,None)()
triple=b'x86_64-pc-windows-msvc'
t=p();msg=s()
assert not fn('GetTargetFromTriple',i,s,p,p)(triple,c.byref(t),c.byref(msg))
m=fn('ModuleCreateWithName',p,s)(b'helix')
fn('SetTarget',None,p,s)(m,triple)
fn('SetModuleInlineAsm',None,p,s)(m,sys.stdin.buffer.read())
tm=fn('CreateTargetMachine',p,p,s,s,s,i,i,i)(t,triple,b'generic',b'',2,0,0)
if fn('TargetMachineEmitToFile',i,p,p,s,i,p)(tm,m,sys.argv[1].encode(),1,c.byref(msg)):sys.exit(msg.value)
