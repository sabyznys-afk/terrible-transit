// Windows-only build shim for the upstream baker (tools/bake_sdf.cpp, left unmodified).
// It writes the field with POSIX open()/write() without O_BINARY, so the Microsoft C runtime
// opens the file in text mode and inserts 0x0D before every 0x0A byte. Linking this file
// makes binary mode the default.
#include <fcntl.h>
#include <stdlib.h>

namespace {
struct BinaryDefault {
    BinaryDefault() { _set_fmode(_O_BINARY); }
} const binaryDefault;
}  // namespace
