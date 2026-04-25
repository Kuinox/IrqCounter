# SPDX-License-Identifier: (LGPL-2.1 OR BSD-2-Clause)

DOTNET   ?= dotnet
CLANG    ?= clang
BPFTOOL  ?= bpftool

DOTNETEBPF_DIR := DotnetEbpf
DNTC_CSPROJ    := $(DOTNETEBPF_DIR)/dntc/Dntc.Cli/Dntc.Cli.csproj

IRQCOUNTER_DIR  := IrqCounter
IRQDEMO_DIR     := IrqDemo
BPF_OUTPUT      := .bpf_output

ARCH := $(shell uname -m \
    | sed 's/x86_64/x86/' \
    | sed 's/aarch64/arm64/' \
    | sed 's/arm.*/arm/' \
    | sed 's/riscv64/riscv/')

VMLINUX := $(DOTNETEBPF_DIR)/vmlinux.h/include/$(ARCH)/vmlinux.h

CLANG_BPF_SYS_INCLUDES := $(shell $(CLANG) -v -E - </dev/null 2>&1 \
    | sed -n '/<...> search starts here:/,/End of search list./{ s| \(/.*\)|-idirafter \1|p }')

IRQCOUNTER_DLL  := $(IRQCOUNTER_DIR)/bin/Release/net8.0/IrqCounter.dll
BPF_C           := $(BPF_OUTPUT)/irq_counter.bpf.c
BPF_TMP_O       := $(BPF_OUTPUT)/irq_counter.tmp.bpf.o
BPF_O           := $(BPF_OUTPUT)/irq_counter.bpf.o
IRQDEMO_BIN     := $(IRQDEMO_DIR)/bin/Release/net8.0/IrqDemo

.PHONY: all clean run

all: $(BPF_O) $(IRQDEMO_BIN)
	@echo ""
	@echo "Build complete. Run with:"
	@echo "  sudo dotnet $(IRQDEMO_BIN).dll $(BPF_O)"

# Step 1: Build the IrqCounter .NET project (produces the DLLs used by dntc)
$(IRQCOUNTER_DLL): $(shell find $(IRQCOUNTER_DIR) -name '*.cs' -o -name '*.csproj')
	$(DOTNET) build -c Release $(IRQCOUNTER_DIR)/IrqCounter.csproj

# Step 2: Run dntc to transpile the eBPF C# code to C
$(BPF_C): $(IRQCOUNTER_DLL) $(IRQCOUNTER_DIR)/irq_counter.manifest.json | $(BPF_OUTPUT)
	$(DOTNET) run --project $(DNTC_CSPROJ) -- $(IRQCOUNTER_DIR)/irq_counter.manifest.json

# Step 3: Compile the generated BPF C code with clang
$(BPF_O): $(BPF_C)
	$(CLANG) -g -O2 -target bpf -D__TARGET_ARCH_$(ARCH) \
		-I$(BPF_OUTPUT) \
		-I$(dir $(VMLINUX)) \
		-I$(DOTNETEBPF_DIR)/libbpf/include/uapi \
		$(CLANG_BPF_SYS_INCLUDES) \
		-c $(BPF_C) -o $(BPF_TMP_O)
	$(BPFTOOL) gen object $(BPF_O) $(BPF_TMP_O)

# Step 4: Build the IrqDemo app
$(IRQDEMO_BIN): $(shell find $(IRQDEMO_DIR) -name '*.cs' -o -name '*.csproj') $(IRQCOUNTER_DLL)
	$(DOTNET) build -c Release $(IRQDEMO_DIR)/IrqDemo.csproj

$(BPF_OUTPUT):
	mkdir -p $@

run: all
	sudo $(DOTNET) run --project $(IRQDEMO_DIR)/IrqDemo.csproj -- $(BPF_O)

clean:
	rm -rf $(BPF_OUTPUT)
	$(DOTNET) clean -c Release $(IRQCOUNTER_DIR)/IrqCounter.csproj
	$(DOTNET) clean -c Release $(IRQDEMO_DIR)/IrqDemo.csproj

.DELETE_ON_ERROR:
.SECONDARY:
