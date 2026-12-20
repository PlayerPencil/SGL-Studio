/* Link-only regression fixture. No startup code or board peripherals. */
ENTRY(ui_init)
EXTERN(sgl_init sgl_task_handler sgl_event_pos_input sgl_fbdev_register)
MEMORY {
  FLASH (rx) : ORIGIN = 0x08000000, LENGTH = 128K
  RAM (rwx) : ORIGIN = 0x20000000, LENGTH = 32K
}
SECTIONS {
  .text : { *(.text*) *(.rodata*) } >FLASH
  .ARM.exidx : { __exidx_start = .; *(.ARM.exidx*) __exidx_end = .; } >FLASH
  .data : { *(.data*) } >RAM AT>FLASH
  .bss (NOLOAD) : { *(.bss*) *(COMMON) } >RAM
  .display (NOLOAD) : { . += 2560; } >RAM
  .stack (NOLOAD) : { . += 2048; } >RAM
  .business (NOLOAD) : { . += 8192; } >RAM
  end = .;
}
