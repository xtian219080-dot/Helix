"""Linux build host: Python, GCC, LLVM 19, GNU binutils, librsvg."""
from pathlib import Path
import subprocess as sp, tempfile,sys,re,os
os.chdir(Path(__file__).resolve().parent)
out=Path('HelixStrand0141.exe').resolve()
with tempfile.TemporaryDirectory() as work:
    w=Path(work)
    logo=Path('island.svg').read_text()
    icon=w/'icon.png'
    import ctypes as ct
    r=ct.CDLL('librsvg-2.so.2')
    r.rsvg_handle_new_from_data.restype=ct.c_void_p
    r.rsvg_handle_get_pixbuf.restype=ct.c_void_p
    data=logo.encode()
    handle=ct.c_void_p(r.rsvg_handle_new_from_data(data,ct.c_size_t(len(data)),None))
    pix=ct.c_void_p(r.rsvg_handle_get_pixbuf(handle))
    if not r.gdk_pixbuf_save(pix,os.fsencode(icon),b'png',None,None):raise ValueError('icon')
    r.gdk_pixbuf_get_pixels.restype=ct.c_void_p
    data=logo.replace("256","28").encode()
    tiny=ct.c_void_p(r.rsvg_handle_get_pixbuf(ct.c_void_p(r.rsvg_handle_new_from_data(data,ct.c_size_t(len(data)),None))))
    assert r.gdk_pixbuf_get_rowstride(tiny)==112
    rgba=ct.string_at(r.gdk_pixbuf_get_pixels(tiny),28*112)
    Path('mark.h').write_text('static const U logoPixels[]={'+','.join(hex(int.from_bytes(rgba[i+3:i+4]+rgba[i:i+3],"big")) for i in range(0,len(rgba),4))+'};\n')
    asm=sp.check_output(['gcc','-S','-O2','-mabi=ms','-mno-red-zone','-fshort-wchar','-fno-asynchronous-unwind-tables','-ffreestanding','-fpie','-fno-stack-protector','-fno-jump-tables','-fno-tree-vectorize','-Wall','island.c','-o','-'],text=True)
    asm=re.sub(r'^\s*\.(file|local|ident|size|type|section\s+\.note).*$', '',asm,flags=re.M)
    asm=re.sub(r'\.section\s+\.rodata.*','.section .rdata,"dr"',asm)
    asm=re.sub(r"\.section\s+\.data.rel.*",".data",asm)
    asm=re.sub(r'\.comm\s+([\w.]+),(\d+),\d+',r'.bss\n.balign 32\n\1: .zero \2\n.data',asm).replace('@PLT','')
    libs={}
    for dll,names in re.findall(r'// DLL (\w+) (.*)',Path('island.c').read_text()):libs[dll]=names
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

    for text in ['Helix Strand 0.14.1','Island','itemA','医学学习','LOCALAPPDATA','https://chatgpt.com/','Microsoft YaHei UI']:
        assert (text+'\0').encode('utf-16le') in out.read_bytes()
