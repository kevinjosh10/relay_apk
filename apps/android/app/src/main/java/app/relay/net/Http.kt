package app.relay.net

import java.io.ByteArrayOutputStream
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URI
import java.net.URL
import java.util.UUID

data class HttpRequest(
    val method: String,
    val url: String,
    val headers: Map<String, String> = emptyMap(),
    val body: ByteArray? = null,
    val contentType: String? = null,
)

class HttpResponse(val status: Int, val body: ByteArray) {
    val ok get() = status in 200..299
    fun text() = String(body, Charsets.UTF_8)
}

/** Seam for tests: the app uses [UrlConnectionTransport]. */
fun interface HttpTransport {
    @Throws(IOException::class)
    fun send(request: HttpRequest): HttpResponse
}

/** Plain HttpURLConnection (no extra dependency). Blocking: call from Dispatchers.IO. */
object UrlConnectionTransport : HttpTransport {
    override fun send(request: HttpRequest): HttpResponse {
        val conn = URL(request.url).openConnection() as HttpURLConnection
        try {
            conn.requestMethod = request.method
            conn.connectTimeout = 15_000
            // A router on this phone or the user's own network (FreeLLMAPI) waits on free upstream models
            // that can take over a minute; anything on the internet keeps the shorter limit.
            val host = runCatching { URI(request.url).host }.getOrNull().orEmpty()
            conn.readTimeout = if (EndpointPolicy.isLoopback(host) || EndpointPolicy.isPrivateLan(host)) 150_000 else 60_000
            conn.instanceFollowRedirects = false // a provider must not bounce a key to another host
            request.headers.forEach { (k, v) -> conn.setRequestProperty(k, v) }
            request.contentType?.let { conn.setRequestProperty("Content-Type", it) }
            if (request.body != null) {
                conn.doOutput = true
                conn.setFixedLengthStreamingMode(request.body.size)
                conn.outputStream.use { it.write(request.body) }
            }
            val status = conn.responseCode
            val stream = if (status >= 400) conn.errorStream else conn.inputStream
            val bytes = stream?.use { it.readBytes() } ?: ByteArray(0)
            return HttpResponse(status, bytes)
        } finally {
            conn.disconnect()
        }
    }
}

/** multipart/form-data body builder (for audio uploads). */
class Multipart {
    val boundary = "relay-" + UUID.randomUUID().toString().replace("-", "")
    private val out = ByteArrayOutputStream()

    fun field(name: String, value: String) = apply {
        write("--$boundary\r\nContent-Disposition: form-data; name=\"$name\"\r\n\r\n$value\r\n")
    }

    fun file(name: String, filename: String, contentType: String, bytes: ByteArray) = apply {
        write("--$boundary\r\nContent-Disposition: form-data; name=\"$name\"; filename=\"$filename\"\r\nContent-Type: $contentType\r\n\r\n")
        out.write(bytes)
        write("\r\n")
    }

    fun build(): Pair<ByteArray, String> {
        write("--$boundary--\r\n")
        return out.toByteArray() to "multipart/form-data; boundary=$boundary"
    }

    private fun write(s: String) = out.write(s.toByteArray(Charsets.UTF_8))
}

/**
 * One rule for every outbound provider call: HTTPS unless the address is this phone itself, and
 * nothing leaves the phone unless the user turned on "Allow cloud providers" (ADR-0002).
 */
object EndpointPolicy {
    sealed interface Result {
        data class Ok(val base: String) : Result
        data class Refused(val reason: String) : Result
    }

    fun resolve(raw: String?, allowCloud: Boolean): Result {
        val trimmed = raw?.trim()?.trimEnd('/').orEmpty()
        val uri = runCatching { URI(trimmed) }.getOrNull()
        if (uri == null || uri.host.isNullOrEmpty() || (uri.scheme != "https" && uri.scheme != "http")) {
            return Result.Refused("Enter a full address starting with https://.")
        }
        val local = isLoopback(uri.host)
        // Plain http only to this phone or a private address on the user's own network (a PC running
        // FreeLLMAPI, say). Anything on the internet must be https. Leaving the phone at all still
        // needs "Allow cloud providers" (below).
        if (uri.scheme == "http" && !local && !isPrivateLan(uri.host)) {
            return Result.Refused("Only https:// addresses are allowed, except for this phone or your own local network.")
        }
        if (!local && !allowCloud) return Result.Refused("Cloud providers are off. Turn on “Allow cloud providers” in API setup to use one.")
        return Result.Ok(trimmed)
    }

    fun isLoopback(host: String): Boolean {
        val h = host.trim('[', ']').lowercase()
        if (h == "localhost") return true
        // Literal addresses only: never resolve a name here (that would itself be a network call).
        if (h.matches(Regex("""\d{1,3}(\.\d{1,3}){3}"""))) return h.startsWith("127.")
        if (h.contains(':')) return h == "::1" || h.replace("0:", ":").trim(':').let { it == "1" }
        return false
    }

    /** Literal RFC 1918 / link-local IPv4 addresses only (no names: no DNS lookups here). */
    fun isPrivateLan(host: String): Boolean {
        val parts = host.split('.')
        if (parts.size != 4) return false
        val n = parts.map { it.toIntOrNull() ?: return false }
        if (n.any { it !in 0..255 }) return false
        return n[0] == 10 || (n[0] == 172 && n[1] in 16..31) || (n[0] == 192 && n[1] == 168) || (n[0] == 169 && n[1] == 254)
    }

    fun join(base: String, path: String) = base.trimEnd('/') + "/" + path.trimStart('/')
}
