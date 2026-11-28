package app.relay.data

import android.content.ContentValues
import android.content.Context
import android.database.sqlite.SQLiteDatabase
import android.database.sqlite.SQLiteOpenHelper

/** What happened to a step, as observed (never assumed). */
enum class Outcome { Completed, Failed, Cancelled, Pending }

data class HistoryEntry(
    val id: Long,
    val at: Long,
    val utterance: String,
    val description: String,
    val outcome: Outcome,
    val detail: String,
    val millis: Int,
)

/**
 * Everything Relay did, on this phone only (SQLite in app-private storage, excluded from backup).
 * Same fields as the Windows history so the two read alike.
 */
class History(context: Context) : SQLiteOpenHelper(context, "history.db", null, 1) {

    override fun onCreate(db: SQLiteDatabase) {
        db.execSQL(
            """CREATE TABLE entries (
                 id INTEGER PRIMARY KEY AUTOINCREMENT,
                 at INTEGER NOT NULL,
                 utterance TEXT NOT NULL,
                 description TEXT NOT NULL,
                 outcome TEXT NOT NULL,
                 detail TEXT NOT NULL,
                 millis INTEGER NOT NULL)""",
        )
        db.execSQL("CREATE INDEX entries_at ON entries(at DESC)")
    }

    override fun onUpgrade(db: SQLiteDatabase, oldVersion: Int, newVersion: Int) = Unit

    fun add(utterance: String, description: String, outcome: Outcome, detail: String, millis: Int) {
        writableDatabase.insert("entries", null, ContentValues().apply {
            put("at", System.currentTimeMillis())
            put("utterance", utterance)
            put("description", description)
            put("outcome", outcome.name)
            put("detail", detail)
            put("millis", millis)
        })
    }

    fun recent(limit: Int = 200): List<HistoryEntry> =
        readableDatabase.rawQuery("SELECT id, at, utterance, description, outcome, detail, millis FROM entries ORDER BY at DESC, id DESC LIMIT ?", arrayOf(limit.toString())).use { c ->
            buildList {
                while (c.moveToNext()) {
                    add(HistoryEntry(c.getLong(0), c.getLong(1), c.getString(2), c.getString(3),
                        runCatching { Outcome.valueOf(c.getString(4)) }.getOrDefault(Outcome.Failed), c.getString(5), c.getInt(6)))
                }
            }
        }

    fun completedCount(): Int =
        readableDatabase.rawQuery("SELECT COUNT(*) FROM entries WHERE outcome = 'Completed'", null).use { c -> if (c.moveToFirst()) c.getInt(0) else 0 }
}
