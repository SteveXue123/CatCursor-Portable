#!/usr/bin/env python3
"""CatCursor Portable v4 builder: refresh-rate patch, custom dot with independent fill diameter
and border thickness, centered anti-aliased rendering, and an embedded color/shape settings dialog.
Builds the v1.1.2-portable release. Requires catcursor_build.py, the original executable,
and CatCursorDotSettings.exe next to this script (or CATCURSOR_ORIGINAL / CATCURSOR_HELPER).
"""
import os, sys, struct, re, hashlib
import pefile
from capstone import *
from capstone.x86 import *
from keystone import *
import catcursor_build as cb

IB=cb.IB
NEW_RVA=0x100000
NEW_VA=IB+NEW_RVA
RAW_SIZE=0x6000
HELPER_OFF=0x1000
BASE_DIR=os.path.dirname(os.path.abspath(__file__))
HELPER_PATH=os.environ.get("CATCURSOR_HELPER", os.path.join(BASE_DIR,"CatCursorDotSettings.exe"))
DATA_OFF=0xC00
TABLE_OFF=0xE00

IMPORTS={
 "RegGetValueW":0x1400a4020,
 "GetDC":0x1400a4480,
 "GetModuleFileNameW":0x1400a42f0,
 "GetModuleHandleW":0x1400a43b8,
 "GetEnvironmentStringsW":0x1400a4250,
 "FreeEnvironmentStringsW":0x1400a4260,
 "GetProcAddress":0x1400a4398,
 "CreateFileW":0x1400a4290,
 "WriteFile":0x1400a4150,
 "CloseHandle":0x1400a4378,
 "CopyIcon":0x1400a44b8,
 "DestroyIcon":0x1400a4538,
 "CreateIconIndirect":0x1400a4548,
 "SetSystemCursor":0x1400a4620,
 "ReleaseDC":0x1400a4668,
 "CreateDIBSection":0x1400a4058,
 "DeleteObject":0x1400a4098,
 "CreateBitmap":0x1400a40a0,
 "CreateProcessW":0x1400a43b0,
}

md=Cs(CS_ARCH_X86,CS_MODE_64); md.detail=True

def assemble_new(text, addr, tokens):
    mapping={}; used={}
    def repl(m):
        name=m.group(1)
        assert name in tokens, "unknown token "+name
        if name not in mapping:
            ph=0x11000000+len(mapping)*0x100
            mapping[name]=ph; used[ph]=name
        return "0x%x" % mapping[name]
    clean=re.sub(r"@([A-Za-z0-9_]+)@",repl,text)
    code=bytes(cb.asm(clean,addr))
    out=bytearray(code)
    for ins in md.disasm(code,addr):
        for op in ins.operands:
            if op.type==X86_OP_MEM and op.mem.base==X86_REG_RIP:
                disp=op.mem.disp & 0xffffffff
                if disp in used:
                    name=used[disp]; target=tokens[name]
                    newdisp=(target-(ins.address+ins.size)) & 0xffffffff
                    start=ins.address-addr; pat=struct.pack("<I",disp)
                    pos=code.find(pat,start,start+ins.size)
                    assert pos>=0,(name,hex(ins.address),code[start:start+ins.size].hex())
                    out[pos:pos+4]=struct.pack("<I",newdisp)
    return bytes(out)

ASM_CUSTOM=r"""
custom_entry:
    cmp dword ptr [rcx + 0x3f5cc], 4
    jne orig_resume
    cmp byte ptr [rcx + 0x3f5e1], 0
    jne cust_ret_true
    cmp dword ptr [rip + @g_active@], 0
    je cust_build
    cmp dword ptr [rip + @g_force@], 0
    je cust_ret_true
cust_build:
    push rbp
    push rbx
    push rsi
    push rdi
    push r12
    push r13
    push r14
    push r15
    sub rsp, 0x1a8
    mov dword ptr [rsp + 0x100], 0x12
    mov dword ptr [rsp + 0xc8], 4
    mov rcx, 0xffffffff80000001
    lea rdx, [rip + @str_subkey@]
    lea r8, [rip + @str_DotDiameter@]
    mov r9d, 0x10
    mov qword ptr [rsp + 0x20], 0
    lea rax, [rsp + 0x100]
    mov qword ptr [rsp + 0x28], rax
    lea rax, [rsp + 0xc8]
    mov qword ptr [rsp + 0x30], rax
    call qword ptr [rip + @IAT_RegGetValueW@]
    mov eax, dword ptr [rsp + 0x100]
    cmp eax, 8
    jb legacy_total_default
    cmp eax, 0x1f
    jbe legacy_total_valid
legacy_total_default:
    mov eax, 0x12
legacy_total_valid:
    mov dword ptr [rsp + 0x100], eax
    mov dword ptr [rsp + 0x104], 0xffffffff
    mov dword ptr [rsp + 0xc8], 4
    mov rcx, 0xffffffff80000001
    lea rdx, [rip + @str_subkey@]
    lea r8, [rip + @str_DotFillDiameter@]
    mov r9d, 0x10
    mov qword ptr [rsp + 0x20], 0
    lea rax, [rsp + 0x104]
    mov qword ptr [rsp + 0x28], rax
    lea rax, [rsp + 0xc8]
    mov qword ptr [rsp + 0x30], rax
    call qword ptr [rip + @IAT_RegGetValueW@]
    mov dword ptr [rsp + 0x108], 0xffffffff
    mov dword ptr [rsp + 0xcc], 4
    mov rcx, 0xffffffff80000001
    lea rdx, [rip + @str_subkey@]
    lea r8, [rip + @str_DotBorderWidth@]
    mov r9d, 0x10
    mov qword ptr [rsp + 0x20], 0
    lea rax, [rsp + 0x108]
    mov qword ptr [rsp + 0x28], rax
    lea rax, [rsp + 0xcc]
    mov qword ptr [rsp + 0x30], rax
    call qword ptr [rip + @IAT_RegGetValueW@]
    mov eax, dword ptr [rsp + 0x104]
    cmp eax, 2
    jb shape_from_legacy
    cmp eax, 0x1f
    ja shape_from_legacy
    mov ecx, dword ptr [rsp + 0x108]
    cmp ecx, 0x0c
    ja shape_from_legacy
    mov edx, ecx
    add edx, edx
    add edx, eax
    cmp edx, 0x1f
    ja shape_from_legacy
    jmp shape_ready
shape_from_legacy:
    mov eax, dword ptr [rsp + 0x100]
    imul ecx, eax, 3
    add ecx, 0x0c
    mov eax, ecx
    xor edx, edx
    mov ecx, 0x19
    div ecx
    cmp eax, 0x0c
    jbe derived_border_ok
    mov eax, 0x0c
derived_border_ok:
    mov dword ptr [rsp + 0x108], eax
    mov ecx, eax
    add ecx, ecx
    mov edx, dword ptr [rsp + 0x100]
    sub edx, ecx
    cmp edx, 2
    jae derived_fill_ok
    mov edx, 2
derived_fill_ok:
    mov dword ptr [rsp + 0x104], edx
shape_ready:
    mov eax, dword ptr [rsp + 0x104]
    mov ecx, dword ptr [rsp + 0x108]
    mov dword ptr [rip + @g_fill_diameter@], eax
    mov dword ptr [rip + @g_border_width@], ecx
    mov edx, ecx
    add edx, edx
    add edx, eax
    mov dword ptr [rip + @g_diameter@], edx
    mov dword ptr [rsp + 0xc0], 0
    mov dword ptr [rsp + 0xc4], 0x00ffffff
    mov dword ptr [rsp + 0xc8], 4
    mov rcx, 0xffffffff80000001
    lea rdx, [rip + @str_subkey@]
    lea r8, [rip + @str_DotFill@]
    mov r9d, 0x10
    mov qword ptr [rsp + 0x20], 0
    lea rax, [rsp + 0xc0]
    mov qword ptr [rsp + 0x28], rax
    lea rax, [rsp + 0xc8]
    mov qword ptr [rsp + 0x30], rax
    call qword ptr [rip + @IAT_RegGetValueW@]
    test eax, eax
    je fill_ok
    mov dword ptr [rsp + 0xc0], 0
fill_ok:
    mov dword ptr [rsp + 0xcc], 4
    mov rcx, 0xffffffff80000001
    lea rdx, [rip + @str_subkey@]
    lea r8, [rip + @str_DotBorder@]
    mov r9d, 0x10
    mov qword ptr [rsp + 0x20], 0
    lea rax, [rsp + 0xc4]
    mov qword ptr [rsp + 0x28], rax
    lea rax, [rsp + 0xcc]
    mov qword ptr [rsp + 0x30], rax
    call qword ptr [rip + @IAT_RegGetValueW@]
    test eax, eax
    je border_ok
    mov dword ptr [rsp + 0xc4], 0x00ffffff
border_ok:
    mov eax, dword ptr [rsp + 0xc0]
    and eax, 0x00ffffff
    mov dword ptr [rsp + 0xc0], eax
    mov eax, dword ptr [rsp + 0xc4]
    and eax, 0x00ffffff
    mov dword ptr [rsp + 0xc4], eax
    mov eax, dword ptr [rsp + 0xc0]
    mov ecx, eax
    and ecx, 0xff
    cvtsi2sd xmm0, ecx
    movsd qword ptr [rsp + 0xd0], xmm0
    mov ecx, eax
    shr ecx, 8
    and ecx, 0xff
    cvtsi2sd xmm0, ecx
    movsd qword ptr [rsp + 0xd8], xmm0
    shr eax, 0x10
    and eax, 0xff
    cvtsi2sd xmm0, eax
    movsd qword ptr [rsp + 0xe0], xmm0
    mov eax, dword ptr [rsp + 0xc4]
    mov ecx, eax
    and ecx, 0xff
    cvtsi2sd xmm0, ecx
    movsd qword ptr [rsp + 0xe8], xmm0
    mov ecx, eax
    shr ecx, 8
    and ecx, 0xff
    cvtsi2sd xmm0, ecx
    movsd qword ptr [rsp + 0xf0], xmm0
    shr eax, 0x10
    and eax, 0xff
    cvtsi2sd xmm0, eax
    movsd qword ptr [rsp + 0xf8], xmm0
    mov eax, dword ptr [rsp + 0x104]
    cvtsi2sd xmm0, eax
    mulsd xmm0, qword ptr [rip + @c_half@]
    movsd qword ptr [rsp + 0x110], xmm0
    mov eax, dword ptr [rsp + 0x108]
    cvtsi2sd xmm1, eax
    addsd xmm1, xmm0
    movsd qword ptr [rsp + 0x108], xmm1
    xorps xmm0, xmm0
    movups xmmword ptr [rsp + 0x40], xmm0
    movups xmmword ptr [rsp + 0x50], xmm0
    movups xmmword ptr [rsp + 0x60], xmm0
    mov dword ptr [rsp + 0x40], 0x28
    mov dword ptr [rsp + 0x44], 0x20
    mov dword ptr [rsp + 0x48], 0xffffffe0
    mov word ptr [rsp + 0x4c], 1
    mov word ptr [rsp + 0x4e], 0x20
    mov dword ptr [rsp + 0x50], 0
    xor ecx, ecx
    call qword ptr [rip + @IAT_GetDC@]
    test rax, rax
    je cust_fail
    mov qword ptr [rsp + 0x90], rax
    mov qword ptr [rsp + 0x20], 0
    mov qword ptr [rsp + 0x28], 0
    mov rcx, qword ptr [rsp + 0x90]
    lea rdx, [rsp + 0x40]
    xor r8d, r8d
    lea r9, [rsp + 0x98]
    call qword ptr [rip + @IAT_CreateDIBSection@]
    mov qword ptr [rsp + 0xa0], rax
    xor ecx, ecx
    mov rdx, qword ptr [rsp + 0x90]
    call qword ptr [rip + @IAT_ReleaseDC@]
    cmp qword ptr [rsp + 0xa0], 0
    je cust_fail
    xor r13d, r13d
    mov rdi, qword ptr [rsp + 0x98]
cc_yloop:
    xor r14d, r14d
cc_xloop:
    mov eax, r14d
    cvtsi2sd xmm0, eax
    subsd xmm0, qword ptr [rip + @c_center@]
    mulsd xmm0, xmm0
    mov eax, r13d
    cvtsi2sd xmm1, eax
    subsd xmm1, qword ptr [rip + @c_center@]
    mulsd xmm1, xmm1
    addsd xmm0, xmm1
    sqrtsd xmm0, xmm0
    movsd xmm1, qword ptr [rsp + 0x108]
    subsd xmm1, xmm0
    maxsd xmm1, qword ptr [rip + @c_zero@]
    minsd xmm1, qword ptr [rip + @c_one@]
    xorpd xmm5, xmm5
    ucomisd xmm1, xmm5
    jbe cc_zero
    movsd xmm2, qword ptr [rsp + 0x110]
    subsd xmm2, xmm0
    maxsd xmm2, xmm5
    minsd xmm2, qword ptr [rip + @c_one@]
    movapd xmm3, xmm1
    subsd xmm3, xmm2
    mulsd xmm2, qword ptr [rip + @c_255@]
    mulsd xmm3, qword ptr [rip + @c_255@]
    mulsd xmm1, qword ptr [rip + @c_255@]
    cvtsd2si eax, xmm1
    and eax, 0xff
    shl eax, 0x18
    mov r15d, eax
    movsd xmm4, qword ptr [rsp + 0xd0]
    mulsd xmm4, xmm2
    movsd xmm5, qword ptr [rsp + 0xe8]
    mulsd xmm5, xmm3
    addsd xmm4, xmm5
    divsd xmm4, qword ptr [rip + @c_255@]
    cvtsd2si ecx, xmm4
    or r15d, ecx
    movsd xmm4, qword ptr [rsp + 0xd8]
    mulsd xmm4, xmm2
    movsd xmm5, qword ptr [rsp + 0xf0]
    mulsd xmm5, xmm3
    addsd xmm4, xmm5
    divsd xmm4, qword ptr [rip + @c_255@]
    cvtsd2si ecx, xmm4
    shl ecx, 8
    or r15d, ecx
    movsd xmm4, qword ptr [rsp + 0xe0]
    mulsd xmm4, xmm2
    movsd xmm5, qword ptr [rsp + 0xf8]
    mulsd xmm5, xmm3
    addsd xmm4, xmm5
    divsd xmm4, qword ptr [rip + @c_255@]
    cvtsd2si ecx, xmm4
    shl ecx, 0x10
    or r15d, ecx
    mov dword ptr [rdi], r15d
    jmp cc_next
cc_zero:
    mov dword ptr [rdi], 0
cc_next:
    add rdi, 4
    inc r14d
    cmp r14d, 0x20
    jb cc_xloop
    inc r13d
    cmp r13d, 0x20
    jb cc_yloop
    xorps xmm0, xmm0
    movups xmmword ptr [rsp + 0x100], xmm0
    movups xmmword ptr [rsp + 0x170], xmm0
    lea rax, [rsp + 0x100]
    mov qword ptr [rsp + 0x20], rax
    mov ecx, 0x20
    mov edx, 0x20
    mov r8d, 1
    mov r9d, 1
    call qword ptr [rip + @IAT_CreateBitmap@]
    mov qword ptr [rsp + 0xa8], rax
    test rax, rax
    jz cust_fail_del_color
    mov dword ptr [rsp + 0x70], 0
    mov dword ptr [rsp + 0x74], 0x10
    mov dword ptr [rsp + 0x78], 0x10
    mov dword ptr [rsp + 0x7c], 0
    mov rax, qword ptr [rsp + 0xa8]
    mov qword ptr [rsp + 0x80], rax
    mov rax, qword ptr [rsp + 0xa0]
    mov qword ptr [rsp + 0x88], rax
    lea rcx, [rsp + 0x70]
    call qword ptr [rip + @IAT_CreateIconIndirect@]
    mov qword ptr [rsp + 0xb0], rax
    mov rcx, qword ptr [rsp + 0xa0]
    call qword ptr [rip + @IAT_DeleteObject@]
    mov rcx, qword ptr [rsp + 0xa8]
    call qword ptr [rip + @IAT_DeleteObject@]
    mov rbx, qword ptr [rsp + 0xb0]
    test rbx, rbx
    jz cust_fail
    lea rdi, [rip + @cursor_ids@]
    xor r12d, r12d
cc_install_loop:
    mov rcx, rbx
    call qword ptr [rip + @IAT_CopyIcon@]
    test rax, rax
    jz cust_fail_del_new
    mov rsi, rax
    mov rcx, rsi
    mov edx, dword ptr [rdi + r12*4]
    call qword ptr [rip + @IAT_SetSystemCursor@]
    test eax, eax
    jz cc_install_badcopy
    inc r12d
    cmp r12d, 9
    jb cc_install_loop
    mov rdi, qword ptr [rip + @g_master@]
    test rdi, rdi
    jz cc_no_old
    mov rcx, rdi
    call qword ptr [rip + @IAT_DestroyIcon@]
cc_no_old:
    mov qword ptr [rip + @g_master@], rbx
    mov eax, dword ptr [rsp + 0xc0]
    mov dword ptr [rip + @g_fill@], eax
    mov eax, dword ptr [rsp + 0xc4]
    mov dword ptr [rip + @g_border@], eax
    mov dword ptr [rip + @g_active@], 1
    mov dword ptr [rip + @g_force@], 0
    mov eax, 1
    jmp cust_epilogue
cc_install_badcopy:
    mov rcx, rsi
    call qword ptr [rip + @IAT_DestroyIcon@]
    jmp cust_fail_del_new
cust_fail_del_color:
    mov rcx, qword ptr [rsp + 0xa0]
    call qword ptr [rip + @IAT_DeleteObject@]
    jmp cust_fail
cust_fail_del_new:
    mov rcx, rbx
    call qword ptr [rip + @IAT_DestroyIcon@]
cust_fail:
    xor eax, eax
cust_epilogue:
    add rsp, 0x1a8
    pop r15
    pop r14
    pop r13
    pop r12
    pop rdi
    pop rsi
    pop rbx
    pop rbp
    ret
cust_ret_true:
    mov al, 1
    ret
orig_resume:
    mov rax, rsp
    push rbp
    push rbx
    jmp 0x14004f995
"""

ASM_CURSOR_MENU=r"""
cursor_menu_entry:
    lea rax, [rip + @cur_table@]
    mov qword ptr [rsp + 0x30], rax
    add rax, 0x90
    mov qword ptr [rsp + 0x38], rax
    lea rdx, [rsp + 0x30]
    lea rcx, [rsp + 0x40]
    call 0x140064140
    jmp 0x140046b69
"""

ASM_APPLY_DOT=r"""
apply_dot_cmd:
    mov dword ptr [rbx + 0x3f5cc], 4
    mov rcx, rbx
    mov qword ptr [rbx + 0x3f700], 0
    mov qword ptr [rbx + 0x3f6f8], 0
    mov qword ptr [rbx + 0x3f6f0], 0
    mov qword ptr [rbx + 0x3f6e8], 0
    mov qword ptr [rbx + 0x3f6e0], 0
    mov byte ptr [rbx + 0x3f6b8], 0
    mov dword ptr [rip + @g_force@], 1
    call 0x14004f7a0
    cmp byte ptr [rbx + 0x3f5de], 0
    jne apply_done
    cmp byte ptr [rbx + 0x3f5e0], 0
    je apply_done
    movzx edx, byte ptr [rbx + 0x3f698]
    mov r8b, 1
    mov rcx, rbx
    call 0x14004f990
apply_done:
    jmp 0x140051077
"""

ASM_OPEN_SETTINGS=r"""
open_dot_settings_cmd:
    sub rsp, 0x420
    xorps xmm0, xmm0
    movups xmmword ptr [rsp + 0x60], xmm0
    movups xmmword ptr [rsp + 0x70], xmm0
    movups xmmword ptr [rsp + 0x80], xmm0
    movups xmmword ptr [rsp + 0x90], xmm0
    movups xmmword ptr [rsp + 0xa0], xmm0
    movups xmmword ptr [rsp + 0xb0], xmm0
    movups xmmword ptr [rsp + 0xc0], xmm0
    mov dword ptr [rsp + 0x60], 0x68
    call qword ptr [rip + @IAT_GetEnvironmentStringsW@]
    test rax, rax
    jz open_settings_done
    mov rbx, rax
    mov rsi, rax
open_env_scan:
    cmp word ptr [rsi], 0
    je open_env_fail
    cmp word ptr [rsi], 0x54
    jne open_env_next
    cmp word ptr [rsi + 2], 0x45
    jne open_env_next
    cmp word ptr [rsi + 4], 0x4d
    jne open_env_next
    cmp word ptr [rsi + 6], 0x50
    jne open_env_next
    cmp word ptr [rsi + 8], 0x3d
    jne open_env_next
    add rsi, 0xa
    lea rdi, [rsp + 0x100]
open_copy_temp:
    mov ax, word ptr [rsi]
    mov word ptr [rdi], ax
    add rsi, 2
    add rdi, 2
    test ax, ax
    jnz open_copy_temp
    cmp word ptr [rdi - 4], 0x5c
    je open_temp_has_sep
    cmp word ptr [rdi - 4], 0x2f
    je open_temp_has_sep
    mov word ptr [rdi - 2], 0x5c
    jmp open_append_name
open_temp_has_sep:
    sub rdi, 2
    jmp open_append_name
open_env_next:
    mov ax, word ptr [rsi]
    add rsi, 2
    test ax, ax
    jnz open_env_next
    jmp open_env_scan
open_env_fail:
    mov rcx, rbx
    call qword ptr [rip + @IAT_FreeEnvironmentStringsW@]
    jmp open_settings_done
open_append_name:
    lea rsi, [rip + @str_embed_name@]
open_copy_embed_name:
    mov ax, word ptr [rsi]
    mov word ptr [rdi], ax
    add rsi, 2
    add rdi, 2
    test ax, ax
    jnz open_copy_embed_name
    mov rcx, rbx
    call qword ptr [rip + @IAT_FreeEnvironmentStringsW@]
    lea rcx, [rsp + 0x100]
    mov edx, 0x40000000
    xor r8d, r8d
    xor r9d, r9d
    mov qword ptr [rsp + 0x20], 2
    mov qword ptr [rsp + 0x28], 0x80
    mov qword ptr [rsp + 0x30], 0
    call qword ptr [rip + @IAT_CreateFileW@]
    mov qword ptr [rsp + 0x320], rax
    cmp rax, -1
    je open_launch_embedded
    mov rcx, rax
    lea rdx, [rip + @embedded_helper@]
    mov r8d, HELPER_SIZE_HEX
    lea r9, [rsp + 0x328]
    mov qword ptr [rsp + 0x20], 0
    call qword ptr [rip + @IAT_WriteFile@]
    mov rcx, qword ptr [rsp + 0x320]
    call qword ptr [rip + @IAT_CloseHandle@]
open_launch_embedded:
    lea rcx, [rsp + 0x100]
    xor edx, edx
    xor r8d, r8d
    xor r9d, r9d
    mov qword ptr [rsp + 0x20], 0
    mov qword ptr [rsp + 0x28], 0
    mov qword ptr [rsp + 0x30], 0
    mov qword ptr [rsp + 0x38], 0
    lea rax, [rsp + 0x60]
    mov qword ptr [rsp + 0x40], rax
    lea rax, [rsp + 0xd0]
    mov qword ptr [rsp + 0x48], rax
    call qword ptr [rip + @IAT_CreateProcessW@]
open_settings_done:
    add rsp, 0x420
    jmp 0x140051077
"""

ASM_DEFAULT_FPS=r"""
default_fps_init:
    mov dword ptr [rdi + 0x3f5c4], 0x4e
    mov dword ptr [rdi + 0x3f5c8], 0xa5
    jmp 0x14005b7f1
"""

ASM_DEFAULT_STYLE=r"""
default_style_init:
    mov dword ptr [rdi + 0x3f5cc], 4
    jmp 0x14005b7f7
"""

def append_reloc_block(data,pe,page,offsets):
    dd=pe.OPTIONAL_HEADER.DATA_DIRECTORY[5]
    old_size=struct.unpack_from("<I",data,dd.get_file_offset()+4)[0]
    off0=pe.get_offset_from_rva(0xff000)
    raw=bytes(data[off0:off0+old_size])
    blocks=[]; i=0
    while i<len(raw):
        pg,bs=struct.unpack_from("<II",raw,i); assert bs>=8 and i+bs<=len(raw)
        blocks.append((pg,raw[i:i+bs])); i+=bs
    assert i==old_size and all(pg!=page for pg,_ in blocks)
    entries=[0xA000 | (o & 0xfff) for o in offsets]
    blk=struct.pack("<II",page,8+2*len(entries))+b"".join(struct.pack("<H",x) for x in entries)
    blocks.append((page,blk)); blocks.sort(key=lambda x:x[0])
    merged=b"".join(b for _,b in blocks)
    assert len(merged)==old_size+len(blk)
    data[off0:off0+len(merged)]=merged
    dd_off=dd.get_file_offset()
    struct.pack_into("<I",data,dd_off+4,len(merged))
    cb.extend_vsize(data,pe,".reloc",len(merged))
    print("  extra relocations: page %#x, %d DIR64 entries, .reloc -> %d bytes" % (page,len(entries),len(merged)))

def add_new_section(data,pe,payload):
    assert len(payload)==RAW_SIZE
    old_count=pe.FILE_HEADER.NumberOfSections
    assert old_count==8
    raw_ptr=len(data)
    assert raw_ptr%0x200==0
    hdr=pe.sections[-1].get_file_offset()+40
    assert all(b==0 for b in data[hdr:hdr+40])
    sh=struct.pack("<8sIIIIIIHHI",b".ccx\0\0\0\0",RAW_SIZE,NEW_RVA,RAW_SIZE,raw_ptr,0,0,0,0,0xE0000060)
    data[hdr:hdr+40]=sh
    struct.pack_into("<H",data,pe.FILE_HEADER.get_file_offset()+2,old_count+1)
    sizeimg_off=pe.OPTIONAL_HEADER.get_file_offset()+56
    old_img=struct.unpack_from("<I",data,sizeimg_off)[0]
    new_img=(NEW_RVA+RAW_SIZE+0xfff)&~0xfff
    assert old_img==0x100000
    struct.pack_into("<I",data,sizeimg_off,new_img)
    data.extend(payload)
    print("  added .ccx RVA %#x raw %#x size %#x; SizeOfImage %#x -> %#x" % (NEW_RVA,raw_ptr,RAW_SIZE,old_img,new_img))

def build_v4(out):
    print("CatCursor v4 build")
    data,pe=cb.fresh()
    cb.widen_validation(data,pe)
    cb.install_wait_compensation(data,pe)
    cb.install_explicit_tier_bypass(data,pe)
    cb.install_new_fps_commands(data,pe)
    cb.install_fps_menu(data,pe)
    cb.extend_vsize(data,pe,".text",0xa3000)
    # allow CursorStyle value 4 in both preference decoders
    cb.patch_bytes(data,pe,0x4f1f8,b"\x03",b"\x04")
    cb.patch_bytes(data,pe,0x4ea69,b"\x03",b"\x04")
    print("  CursorStyle validation widened to 0..4")
    helper_bytes=open(HELPER_PATH,"rb").read()
    assert 0x1000<len(helper_bytes)<RAW_SIZE-HELPER_OFF, "bad embedded helper size"
    print("  embedded color/size/border dialog: %d bytes at RVA %#x" % (len(helper_bytes),NEW_RVA+HELPER_OFF))
    blob=bytearray(RAW_SIZE)
    tokens={("IAT_"+k):v for k,v in IMPORTS.items()}
    dpos=DATA_OFF
    def put(name,raw,align=1):
        nonlocal dpos
        va=NEW_VA+dpos
        while va % align: raw=b"\0"+raw; va=NEW_VA+dpos
        # pad before rather than prefix
    # use simple explicit aligned writer below
    def put(name,raw,align=1):
        nonlocal dpos
        while (NEW_RVA+dpos)%align: dpos+=1
        assert dpos+len(raw)<=TABLE_OFF, "new section data overflow"
        blob[dpos:dpos+len(raw)]=raw
        tokens[name]=NEW_VA+dpos
        dpos+=len(raw)
        return NEW_VA+dpos-len(raw)
    def wide(s): return s.encode("utf-16le")+b"\0\0"
    put("str_subkey",wide(r"Software\CatCursor"),2)
    put("str_DotFill",wide("DotFill"),2)
    put("str_DotBorder",wide("DotBorder"),2)
    put("str_DotDiameter",wide("DotDiameter"),2)
    put("str_DotFillDiameter",wide("DotFillDiameter"),2)
    put("str_DotBorderWidth",wide("DotBorderWidth"),2)
    put("str_kernel32",wide("kernel32.dll"),2)
    put("str_GetTempPathW",wide("GetTempPathW"),2)
    put("str_embed_name",wide("CatCursorDotUI.exe"),2)
    tokens["embedded_helper"]=NEW_VA+HELPER_OFF
    put("cursor_ids",struct.pack("<9I",32512,32513,32514,32515,32516,32648,32649,32650,32651),4)
    for name,val in [("c_zero",0.0),("c_one",1.0),("c_center",15.5),("c_half",0.5),("c_255",255.0)]:
        put(name,struct.pack("<d",val),8)
    put("g_master",b"\0"*8,8)
    put("g_active",b"\0"*4,4)
    put("g_force",b"\0"*4,4)
    put("g_fill",b"\0"*4,4)
    put("g_border",b"\0"*4,4)
    put("g_diameter",b"\0"*4,4)
    put("g_fill_diameter",b"\0"*4,4)
    put("g_border_width",b"\0"*4,4)
    custom_zh=put("str_custom_zh",wide("圆点光标"),2)
    custom_en=put("str_custom_en",wide("Custom Dot"),2)
    colors_zh=put("str_colors_zh",wide("圆点颜色…"),2)
    colors_en=put("str_colors_en",wide("Dot Colors…"),2)
    tokens["cur_table"]=NEW_VA+TABLE_OFF
    entries=[
        (1030,0,0x1400b23f8,0x1400b2410),
        (1032,2,0x1400b2438,0x1400b2450),
        (1033,3,0x1400b2480,0x1400b2490),
        (1031,1,0x1400b24b0,0x1400b24c0),
        (1034,4,custom_zh,custom_en),
        (1008,-1,colors_zh,colors_en),
    ]
    table=b"".join(struct.pack("<iiQQ",*e) for e in entries)
    assert len(table)==144
    blob[TABLE_OFF:TABLE_OFF+144]=table
    print("  new section data used %#x bytes; table at +%#x" % (dpos-DATA_OFF,TABLE_OFF))
    code_end=0
    def add_code(text,align=16):
        nonlocal code_end
        pad_start=code_end
        while code_end%align: code_end+=1
        if code_end>pad_start: blob[pad_start:code_end]=b"\x90"*(code_end-pad_start)
        voff=code_end; addr=NEW_VA+voff
        enc=assemble_new(text,addr,tokens)
        assert voff+len(enc)<=DATA_OFF,"new code overlap data: %d bytes at %#x" % (len(enc),voff)
        blob[voff:voff+len(enc)]=enc
        code_end=voff+len(enc)
        return addr,len(enc)
    entry_addr,entry_len=add_code(ASM_CUSTOM,16)
    menu_addr,menu_len=add_code(ASM_CURSOR_MENU,16)
    apply_addr,apply_len=add_code(ASM_APPLY_DOT,16)
    open_addr,open_len=add_code(ASM_OPEN_SETTINGS.replace("HELPER_SIZE_HEX","0x%x" % len(helper_bytes)),16)
    def_fps_addr,def_fps_len=add_code(ASM_DEFAULT_FPS,16)
    def_style_addr,def_style_len=add_code(ASM_DEFAULT_STYLE,16)
    print("  code: entry %#x (%d) menu %#x (%d) apply %#x (%d) open %#x (%d) defaults %#x/%#x; total %#x" % (entry_addr,entry_len,menu_addr,menu_len,apply_addr,apply_len,open_addr,open_len,def_fps_addr,def_style_addr,code_end))
    # hooks
    cb.patch_bytes(data,pe,0x4f990,bytes.fromhex("488bc45553"),cb.jmp_rel32(IB+0x4f995,entry_addr))
    # The 5-byte JMP occupies the first 5 of the 7 replaced bytes; its next RIP is 0x4692e.
    cb.patch_bytes(data,pe,0x46929,bytes.fromhex("8b432c89442460"),cb.jmp_rel32(IB+0x4692e,menu_addr)+b"\x90\x90")
    # Portable fresh-profile defaults: 165 FPS and Custom Dot when no saved prefs exist.
    cb.patch_bytes(data,pe,0x5b7e6,bytes.fromhex("48c787c4f503004e000000"),cb.jmp_rel32(IB+0x5b7eb,def_fps_addr)+b"\x90"*6)
    cb.patch_bytes(data,pe,0x5b7f1,bytes.fromhex("89b7ccf50300"),cb.jmp_rel32(IB+0x5b7f6,def_style_addr)+b"\x90")
    # handler table: cmd1034 -> apply; cmd1008 -> open helper; cmd1009 -> apply
    for idx,addr in [(33,apply_addr),(7,open_addr),(8,apply_addr)]:
        off=pe.get_offset_from_rva(0x510ec+4*idx)
        old=struct.unpack_from("<i",data,off)[0]
        assert old==0x51077,(idx,hex(old))
        struct.pack_into("<i",data,off,addr-IB)
    # DIR64 relocations for the six table entries' label pointers
    offs=[]
    for i in range(len(entries)):
        base=NEW_RVA+TABLE_OFF+i*24
        offs += [base+8,base+16]
    append_reloc_block(data,pe,NEW_RVA,offs)
    blob[HELPER_OFF:HELPER_OFF+len(helper_bytes)]=helper_bytes
    add_new_section(data,pe,bytes(blob))
    cb.finish(data,out)

if __name__=="__main__":
    out=sys.argv[1] if len(sys.argv)>1 else os.path.join(BASE_DIR,"build","CatCursor.exe")
    os.makedirs(os.path.dirname(os.path.abspath(out)),exist_ok=True)
    build_v4(out)
