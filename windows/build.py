"""Linux build host: Node, Python, GCC, LLVM 19, GNU binutils, librsvg."""
from pathlib import Path
import subprocess as sp, tempfile,sys,re,os
os.chdir(Path(__file__).resolve().parent)
sp.run(['node','build.mjs'],cwd='..',check=True)
out=Path('Helix.exe').resolve()
page=Path('../Helix.html').resolve()
with tempfile.TemporaryDirectory() as work:
    w=Path(work)
    logo=re.search('<svg.*?</svg>',Path('../template.html').read_text()).group().replace('<svg ','<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" ')
    icon=w/'icon.png'
    import ctypes as ct
    r=ct.CDLL('librsvg-2.so.2')
    r.rsvg_handle_new_from_data.restype=ct.c_void_p
    r.rsvg_handle_get_pixbuf.restype=ct.c_void_p
    data=logo.encode()
    handle=ct.c_void_p(r.rsvg_handle_new_from_data(data,ct.c_size_t(len(data)),None))
    pix=ct.c_void_p(r.rsvg_handle_get_pixbuf(handle))
    if not r.gdk_pixbuf_save(pix,os.fsencode(icon),b'png',None,None):raise ValueError('icon')
    asm=sp.check_output(['gcc','-S','-Os','-mabi=ms','-mno-red-zone','-fshort-wchar','-fno-asynchronous-unwind-tables','-ffreestanding','-fpie','-fno-stack-protector',f'-DPAGE_SIZE={page.stat().st_size}','launcher.c','-o','-'],text=True)
    asm=re.sub(r'^\s*\.(file|local|ident|size|type|section\s+\.note).*$', '',asm,flags=re.M)
    asm=re.sub(r'\.section\s+\.rodata.*','.section .rdata,"dr"',asm)
    asm=re.sub(r'\.comm\s+(\w+),(\d+),32',r'.bss\n.balign 32\n\1: .zero \2',asm).replace('@PLT','')
    asm+=f'\n.section .rdata,"dr"\npage: .incbin "{page}"\n'
    libs={'KERNEL32':'GetEnvironmentVariableW GetFileAttributesW CreateDirectoryW CreateFileW WriteFile CloseHandle MoveFileExW DeleteFileW ExitProcess CreateProcessW','USER32':'MessageBoxW','SHLWAPI':'UrlCreateFromPathW'}
    for dll,names in libs.items():
        asm+=f'.section .idata$2,"dw"\n.rva lookup{dll}\n.long 0,0\n.rva dll{dll}\n.rva iat{dll}\n'
        for i,label in [(4,'lookup'),(5,'iat')]:
            asm+=f'.section .idata${i},"dw"\n{label}{dll}:\n'
            for name in names.split():
                if i==5:asm+=f'ptr{name}:\n'
                asm+=f'.rva sym{name}\n.long 0\n'
            asm+='.quad 0\n'
        asm+=f'.section .idata$6,"dw"\ndll{dll}: .asciz "{dll}.dll"\n'
        for name in names.split():
            asm+=f'.balign 2\nsym{name}: .short 0\n.asciz "{name}"\n'
        asm+='.text\n'
        for name in names.split():asm+=f'{name}: jmp *ptr{name}(%rip)\n'
    asm+=f"""
.section .rsrc,"dr"
.long 0,0,0,131072
.long 3,2147483680,14,2147483728
.long 0,0,0,65536,1,2147483704
.long 0,0,0,65536,0,128
.long 0,0,0,65536,1,2147483752
.long 0,0,0,65536,0,144
.rva image
.long {icon.stat().st_size},0,0
.rva group
.long 20,0,0
group: .short 0,1,1
.long 0
.short 1,32
.long {icon.stat().st_size}
.short 1
image: .incbin "{icon}"
"""
    obj=w/'win.obj'
    sp.run([sys.executable,'coff.py',str(obj)],input=asm.encode(),check=True)
    sp.run(['ld','-mi386pep','--no-insert-timestamp','--subsystem','windows:6.0','--entry','start','-s','-o',str(out),str(obj)],check=True)
    assert out.read_bytes().count(page.read_bytes())==1
