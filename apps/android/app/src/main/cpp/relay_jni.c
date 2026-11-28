// JNI bridge to relay-core's C ABI (ADR-0003). Strings cross as UTF-8 byte arrays, not jstring,
// because JNI's "modified UTF-8" differs from real UTF-8 for emoji and NUL, which Rust would reject.
#include <jni.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

extern uint32_t relay_core_abi_version(void);
extern char *relay_core_call(const char *request_json);
extern void relay_core_free(char *response);

JNIEXPORT jint JNICALL
Java_app_relay_core_RelayCoreNative_abiVersion(JNIEnv *env, jclass cls) {
    (void)env;
    (void)cls;
    return (jint)relay_core_abi_version();
}

JNIEXPORT jbyteArray JNICALL
Java_app_relay_core_RelayCoreNative_call(JNIEnv *env, jclass cls, jbyteArray request) {
    (void)cls;
    jsize len = (*env)->GetArrayLength(env, request);
    char *buf = (char *)malloc((size_t)len + 1);
    if (buf == NULL) {
        return NULL;
    }
    (*env)->GetByteArrayRegion(env, request, 0, len, (jbyte *)buf);
    buf[len] = '\0';

    char *response = relay_core_call(buf);
    free(buf);
    if (response == NULL) {
        return NULL;
    }
    size_t out_len = strlen(response);
    jbyteArray out = (*env)->NewByteArray(env, (jsize)out_len);
    if (out != NULL) {
        (*env)->SetByteArrayRegion(env, out, 0, (jsize)out_len, (const jbyte *)response);
    }
    relay_core_free(response);
    return out;
}
