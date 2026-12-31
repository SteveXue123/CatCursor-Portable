#!/usr/bin/env python3
"""CatCursor low-level PE patching helpers and early high-refresh experiments.
The public portable release is built by catcursor_build_v2.py, which imports this module.
"""
import pefile, struct, sys, os, hashlib
from keystone import *
BASE_DIR=os.path.dirname(os.path.abspath(__file__))
SRC=os.environ.get("CATCURSOR_ORIGINAL", os.path.join(BASE_DIR,"CatCursor.original.exe"))
ORIG_SHA="56744b5a39e7a02139df306210be2e5ef97340b3a719c694d72728537500b0b5"
IB=0x140000000
TEXT_CAVE=0xa3e80
TEXT_CAVE2=0xa3f00
TEXT_CAVE3=0xa3f80
RDATA_CAVE=0xc74a0
ks=Ks(KS_ARCH_X86,KS_MODE_64); ks.syntax=KS_OPT_SYNTAX_INTEL
def asm(code,addr):
    enc,count=ks.asm(code,addr)
    assert enc is not None
    return bytes(enc)
def fresh():
    data=bytearray(open(SRC,"rb").read()); assert hashlib.sha256(data).hexdigest()==ORIG_SHA
    pe=pefile.PE(data=bytes(data), fast_load=False)
    return data,pe
def patch_bytes(data,pe,rva,old,new):
    assert len(old)==len(new), (len(old),len(new))
    off=pe.get_offset_from_rva(rva)
    cur=bytes(data[off:off+len(old)])
    assert cur==old, "RVA %#x: expected %s got %s" % (rva,old.hex(),cur.hex())
    data[off:off+len(new)]=new
def write_rva(data,pe,rva,blob,expected_zero=True):
    off=pe.get_offset_from_rva(rva)
    if expected_zero: assert all(b==0 for b in data[off:off+len(blob)]), "cave overlap RVA %#x" % rva
    data[off:off+len(blob)]=blob
def extend_vsize(data,pe,name,new_size):
    s=next(s for s in pe.sections if s.Name.rstrip(b"\0")==name.encode())
    off=s.get_file_offset()
    old=struct.unpack_from("<I",data,off+8)[0]
    if new_size>old: struct.pack_into("<I",data,off+8,new_size)
    print("  %s: VirtualSize %#x -> %#x" % (name,old,max(old,new_size)))
def jmp_rel32(src_next,dst): return b"\xe9"+struct.pack("<i",dst-src_next)
def widen_validation(data,pe):
    patch_bytes(data,pe,0x4f191,b"\x3c",b"\xf0")
    patch_bytes(data,pe,0x4f194,bytes.fromhex("48ba0100004000000010480fa3ca7308"),b"\x90"*16)
    patch_bytes(data,pe,0x4ea26,b"\x3c",b"\xf0")
    patch_bytes(data,pe,0x4ea29,bytes.fromhex("48ba0100004000000010480fa3ca7306"),b"\x90"*16)
def bypass_tiers_all(data,pe):
    patch_bytes(data,pe,0x55026,bytes.fromhex("4183f80275073bd10f4ccaeb144183f801750cb93c0000003bd10f4ccaeb028bca"),bytes.fromhex("8bca")+b"\x90"*31)
# Timer periods, EWMA work time and wakeup overhead are in 100 ns units here.
WAIT_MARGIN_MS=0.45
def install_wait_compensation(data,pe,credit_ms=None):
    if credit_ms is None: credit_ms=WAIT_MARGIN_MS
    credit_q=struct.unpack("<Q",struct.pack("<d",credit_ms*10000.0))[0]
    cave=IB+TEXT_CAVE
    code=asm("""
        divsd xmm1, xmm0
        movsd xmm0, qword ptr [r10 + 0x3f738]
        mulsd xmm0, qword ptr [rip + consts]
        addsd xmm0, qword ptr [rip + consts + 16]
        addsd xmm1, xmm0
        minsd xmm1, qword ptr [rip + consts + 8]
        cvttsd2si rax, xmm1
        mov qword ptr [rsp + 0x60], rax
        jmp 0x14005509c
        consts:
        .quad 0x40c3880000000000
        .quad 0xc08f400000000000
        .quad 0x%016x
    """ % credit_q, cave)
    write_rva(data,pe,TEXT_CAVE,code)
    old=bytes.fromhex("f20f5ec8f2480f2cc14889442460")
    jump=jmp_rel32(IB+0x55093,IB+TEXT_CAVE)
    patch_bytes(data,pe,0x5508e,old,jump+b"\x90"*(len(old)-len(jump)))
    print("  wait compensation cave",hex(cave),len(code),"bytes; credit_ms",credit_ms)
    return cave+len(code)
def finish(data,out):
    open(out,"wb").write(data)
    print("wrote",out,len(data),hashlib.sha256(data).hexdigest())
def build_stage4(out,credit_ms):
    print("stage4: validation widened + tiers bypassed + wait compensation credit",credit_ms)
    data,pe=fresh()
    widen_validation(data,pe)
    bypass_tiers_all(data,pe)
    install_wait_compensation(data,pe,credit_ms)
    extend_vsize(data,pe,".text",TEXT_CAVE-0x1000+0x80)
    finish(data,out)
TIER_CAVE=0xa3ee0
HANDLER_CAVE=0xa3f40
MENU_CAVE=0xa3fa0
RDATA_STRINGS=0xc74a0
RDATA_TABLE=0xc74d0
def install_explicit_tier_bypass(data,pe):
    """Keep original adaptive behavior for Auto/30/60; explicit caps above 60 skip the low-power tier caps."""
    addr=IB+TIER_CAVE
    code=asm("""
        test edx, edx
        jg explicit
        cmp ebx, r9d
        jmp 0x140055016
        explicit:
        mov rbx, qword ptr [rsp + 0x50]
        cmp edx, 0x3c
        jbe orig_tier
        mov ecx, edx
        jmp 0x140055047
        orig_tier:
        jmp 0x140055026
    """,addr)
    write_rva(data,pe,TIER_CAVE,code)
    old=bytes.fromhex("7f0e413bd9")
    patch_bytes(data,pe,0x55011,old,jmp_rel32(IB+0x55016,addr))
    print("  tier-bypass cave",hex(addr),len(code),"bytes")
    return addr+len(code)
def install_new_fps_commands(data,pe):
    addr=IB+HANDLER_CAVE
    stubs={}
    for idx,value in [(4,120),(5,144),(6,165)]:
        stub=asm("""
            mov dword ptr [rbx + 0x3f5c8], 0x%x
            mov rcx, rbx
            call 0x14004f7a0
            jmp 0x140051077
        """ % value, addr)
        stubs[1001+idx]=(addr,value,stub)
        off=pe.get_offset_from_rva(0x510ec+4*idx)
        old=struct.unpack_from("<i",data,off)[0]
        assert old==0x51077, "unexpected command-table entry %d: %#x" % (idx,old)
        struct.pack_into("<i",data,off,addr-IB)
        print("  FPS command %d -> %d FPS: stub %#x (%d bytes)" % (1001+idx,value,addr,len(stub)))
        addr+=len(stub)
    write_rva(data,pe,HANDLER_CAVE,b"".join(stub for _,_,stub in stubs.values()))
    return addr
def install_menu_base_relocations(data,pe,entry_count=6):
    """Add DIR64 base relocations for the label pointers in our new menu table."""
    reloc=next(s for s in pe.sections if s.Name.rstrip(b"\0")==b".reloc")
    dd=pe.OPTIONAL_HEADER.DATA_DIRECTORY[5]
    old_size=dd.Size; dd_off=dd.get_file_offset()
    assert old_size==reloc.Misc_VirtualSize and dd_off, (old_size,dd_off)
    page=RDATA_TABLE & ~0xfff
    offsets=[]
    for i in range(entry_count):
        base=RDATA_TABLE+i*24
        offsets += [0xA000 | ((base+8) & 0xfff), 0xA000 | ((base+16) & 0xfff)]
    our_block=struct.pack("<II",page,8+2*len(offsets))+b"".join(struct.pack("<H",x) for x in offsets)
    # Windows expects relocation blocks ordered by page RVA; merge ours into the existing list.
    raw=pe.get_data(reloc.VirtualAddress,old_size); blocks=[]; i=0
    while i<len(raw):
        pg,bs=struct.unpack_from("<II",raw,i); assert bs>=8 and i+bs<=len(raw)
        blocks.append((pg,raw[i:i+bs])); i+=bs
    assert i==old_size and all(pg!=page for pg,_ in blocks)
    blocks.append((page,our_block)); blocks.sort(key=lambda x:x[0])
    merged=b"".join(b for _,b in blocks)
    new_size=len(merged)
    assert new_size==old_size+len(our_block)
    write_rva(data,pe,reloc.VirtualAddress,merged,expected_zero=False)
    struct.pack_into("<I",data,dd_off+4,new_size)
    extend_vsize(data,pe,".reloc",new_size)
    print("  base relocations: %d DIR64 entries, sorted into %d blocks, .reloc size %#x -> %#x" % (len(offsets),len(blocks),old_size,new_size))
def install_fps_menu(data,pe):
    assert IB+RDATA_STRINGS==0x1400c74a0
    strings=b"".join(s.encode("utf-16le")+b"\x00\x00" for s in ["120 FPS","144 FPS","165 FPS"])
    assert len(strings)==48
    auto_zh,auto_en=0x1400b2590,0x1400b25a0
    fps60, fps30=0x1400b25c0,0x1400b25d0
    opt120,opt144,opt165=IB+RDATA_STRINGS,IB+RDATA_STRINGS+16,IB+RDATA_STRINGS+32
    # {command id, numeric value matched against FpsCap, Chinese label, English label}
    entries=[(1015,0,auto_zh,auto_en),(1017,30,fps30,fps30),(1016,60,fps60,fps60),
             (1005,120,opt120,opt120),(1006,144,opt144,opt144),(1007,165,opt165,opt165)]
    table=b"".join(struct.pack("<iiQQ",*e) for e in entries)
    assert len(table)==144
    write_rva(data,pe,RDATA_STRINGS,strings+table)
    extend_vsize(data,pe,".rdata",(RDATA_TABLE+len(table))-0xa4000)
    install_menu_base_relocations(data,pe,len(entries))
    addr=IB+MENU_CAVE
    disp=(IB+RDATA_TABLE)-(addr+7)
    code=asm("""
        lea rax, [rip + 0x%x]
        mov qword ptr [rsp + 0x30], rax
        add rax, 0x90
        mov qword ptr [rsp + 0x38], rax
        lea rdx, [rsp + 0x30]
        lea rcx, [rsp + 0x40]
        call 0x140064140
        jmp 0x140046b69
    """ % disp,addr)
    write_rva(data,pe,MENU_CAVE,code)
    old=bytes.fromhex("4584c07408")
    patch_bytes(data,pe,0x46a60,old,jmp_rel32(IB+0x46a65,addr))
    print("  FPS menu cave",hex(addr),len(code),"bytes; static table",hex(IB+RDATA_TABLE),"6 entries")
    return addr+len(code)
def build_final(out,credit_ms=None):
    print("CatCursor high-refresh build")
    data,pe=fresh()
    widen_validation(data,pe)
    end_wait=install_wait_compensation(data,pe,credit_ms)
    end_tier=install_explicit_tier_bypass(data,pe)
    end_handler=install_new_fps_commands(data,pe)
    end_menu=install_fps_menu(data,pe)
    end=max(end_wait,end_tier,end_handler,end_menu)
    assert end<=IB+0xa4000, "text cave overflow: %#x" % end
    print("  text caves end at RVA %#x" % (end-IB))
    extend_vsize(data,pe,".text",0xa3000)
    finish(data,out)
if __name__=="__main__":
    # Earlier refresh-rate-only experiment; not the public portable release.
    lab=os.path.join(BASE_DIR,"build")
    os.makedirs(lab,exist_ok=True)
    credit=float(sys.argv[1]) if len(sys.argv)>1 else WAIT_MARGIN_MS
    build_final(os.path.join(lab,"CatCursor.fps-only.exe"),credit)
