package com.kebechet.watchious.live

import android.app.AlarmManager
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Person
import android.app.RemoteInput
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.os.Build
import android.util.Base64
import org.json.JSONArray
import org.json.JSONObject
import java.time.Duration
import java.time.Instant
import java.time.ZoneId

private const val ID = "watchious_notification"
private const val ANSWER = "watchious_notification_response"
private const val ROUTE = "watchious_notification_route"
private const val TEXT = "watchious_notification_text"

// The app's notifications, as LiveNotifications.cs describes them. One that comes later waits here with an alarm, as this process may have
// ended by then. In an app without live mode WearOSNotificationContent.cs and WearOSNotificationIntents.cs do the same in C#, so what is
// not obvious here is explained there.
internal class LiveNotifications(private val context: Context) {
    private val manager = context.getSystemService(NotificationManager::class.java)
    private val alarms = context.getSystemService(AlarmManager::class.java)
    // By their id, each with the "time" it comes at.
    private val waiting = context.getSharedPreferences("watchious_notifications", Context.MODE_PRIVATE)

    // For a new run of the app, which sends what still waits.
    fun start(channels: JSONArray) {
        waiting.all.keys.forEach { stopWaiting(it.toInt()) }
        channels.objects().forEach { createChannel(it.getString("id"), it.getString("name"), it.text("description"), it.getBoolean("isPassive"), it.getBoolean("isSilent")) }
    }

    fun show(notification: JSONObject) {
        val delay = notification.getLong("delay")
        stopWaiting(notification.getInt("id"))
        if (delay > 0) {
            waitUntil(System.currentTimeMillis() + delay, notification)
        } else {
            post(notification)
        }
    }

    fun showWaiting(id: Int) {
        val notification = JSONObject(waiting.getString(id.toString(), null) ?: return)
        stopWaiting(id)
        post(notification)
        nextTime(notification)?.let { waitUntil(it, notification) }
    }

    fun cancel(id: Int) {
        stopWaiting(id)
        hide(id)
    }

    fun cancelAll() {
        waiting.all.keys.forEach { stopWaiting(it.toInt()) }
        manager.cancelAll()
    }

    private fun waitUntil(time: Long, notification: JSONObject) {
        val id = notification.getInt("id")
        waiting.edit().putString(id.toString(), notification.put("time", time).toString()).apply()
        // Only on Android 12 can the user take the exact ones away.
        if (Build.VERSION.SDK_INT < 31 || alarms.canScheduleExactAlarms()) {
            alarms.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, time, alarm(id))
        } else {
            alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, time, alarm(id))
        }
    }

    private fun stopWaiting(id: Int) {
        alarms.cancel(alarm(id))
        waiting.edit().remove(id.toString()).apply()
    }

    private fun alarm(id: Int): PendingIntent {
        val intent = Intent(context, LiveNotificationReceiver::class.java).setIdentifier("watchious_alarm").putExtra(ID, id)
        return PendingIntent.getBroadcast(context, id, intent, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
    }

    // Null when it comes only once. A daily one keeps its time of day (NotificationRepeats.cs).
    private fun nextTime(notification: JSONObject): Long? {
        val now = Instant.now()
        var next = Instant.ofEpochMilli(notification.getLong("time")).atZone(ZoneId.systemDefault())
        do {
            next = when (notification.getString("repeat")) {
                "Daily" -> next.plusDays(1)
                "Weekly" -> next.plusWeeks(1)
                "Interval" -> next.plus(Duration.ofMillis(notification.getLong("interval")))
                else -> return null
            }
        } while (next.toInstant() <= now)
        return next.toInstant().toEpochMilli()
    }

    private fun post(notification: JSONObject) {
        val id = notification.getInt("id")
        val group = notification.text("group")
        val channel = notification.text("channel") ?: createDefaultChannel()
        val builder = builder(channel, group)
            .setContentTitle(notification.getString("title"))
            .setContentText(notification.text("body"))
            .setSubText(notification.text("subtitle"))
            .setStyle(style(notification))
            .setContentIntent(openApp(notification, actionId = null, PendingIntent.FLAG_IMMUTABLE))
            .setAutoCancel(true)
        notification.getJSONArray("actions").objects().forEach { builder.addAction(action(notification, it)) }
        notification.text("dismissalId")?.let { builder.extend(Notification.WearableExtender().setDismissalId(it)) }
        manager.notify(id, builder.build())
        if (group != null && hasOthers(group, id)) {
            val summary = builder(channel, group).setGroupSummary(true).setGroupAlertBehavior(Notification.GROUP_ALERT_CHILDREN)
            manager.notify(SUMMARY_TAG + group, 0, summary.build())
        }
    }

    private fun hide(id: Int) {
        manager.cancel(id)
        manager.activeNotifications.filter { it.tag?.startsWith(SUMMARY_TAG) == true && !hasOthers(it.notification.group, id) }
            .forEach { manager.cancel(it.tag, it.id) }
    }

    private fun hasOthers(group: String, id: Int) =
        manager.activeNotifications.any { it.tag == null && it.id != id && it.notification.group == group }

    private fun builder(channel: String, group: String?) =
        Notification.Builder(context, channel).setSmallIcon(android.R.drawable.ic_dialog_info).setGroup(group)

    private fun createChannel(id: String, name: String, description: String? = null, isPassive: Boolean = false, isSilent: Boolean = false) {
        val channel = NotificationChannel(id, name, if (isPassive) NotificationManager.IMPORTANCE_LOW else NotificationManager.IMPORTANCE_HIGH)
        channel.description = description
        channel.enableVibration(!isSilent)
        if (isSilent) {
            channel.setSound(null, null)
        }
        manager.createNotificationChannel(channel)
    }

    private fun createDefaultChannel(): String {
        createChannel(DEFAULT_CHANNEL, "Notifications")
        return DEFAULT_CHANNEL
    }

    private fun style(notification: JSONObject): Notification.Style {
        val messages = notification.optJSONArray("messages")?.objects().orEmpty()
        if (messages.isNotEmpty()) {
            return chat(notification.getString("title"), messages)
        }
        val body = notification.text("body")
        val picture = notification.text("picture")?.let(::readPicture) ?: return Notification.BigTextStyle().bigText(body)
        return Notification.BigPictureStyle().bigPicture(picture).setSummaryText(body)
    }

    private fun chat(title: String, messages: List<JSONObject>): Notification.Style {
        val chat = Notification.MessagingStyle(person("Me"))
        messages.forEach {
            chat.addMessage(Notification.MessagingStyle.Message(it.getString("text"), it.getLong("time"), person(it.getString("sender"))))
        }
        if (messages.distinctBy { it.getString("sender") }.size > 1) {
            chat.setConversationTitle(title).setGroupConversation(true)
        }
        return chat
    }

    private fun person(name: String) = Person.Builder().setName(name).build()

    private fun readPicture(base64: String): Bitmap? {
        val bytes = Base64.decode(base64, Base64.DEFAULT)
        val size = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        BitmapFactory.decodeByteArray(bytes, 0, bytes.size, size)
        val options = BitmapFactory.Options().apply { inSampleSize = maxOf(1, maxOf(size.outWidth, size.outHeight) / LONGEST_PICTURE_SIDE) }
        return BitmapFactory.decodeByteArray(bytes, 0, bytes.size, options)
    }

    private fun action(notification: JSONObject, action: JSONObject): Notification.Action {
        val id = action.getString("id")
        val placeholder = action.text("placeholder")
        val mutability = when {
            placeholder == null -> PendingIntent.FLAG_IMMUTABLE
            Build.VERSION.SDK_INT >= 31 -> PendingIntent.FLAG_MUTABLE
            else -> 0
        }
        val intent = if (action.getBoolean("opensApp")) openApp(notification, id, mutability) else sendAnswer(notification, id, mutability)
        val builder = Notification.Action.Builder(null, action.getString("title"), intent)
        if (placeholder != null) {
            val replies = action.getJSONArray("replies")
            val choices = Array(replies.length()) { replies.getString(it) }
            builder.addRemoteInput(RemoteInput.Builder(TEXT).setLabel(placeholder).setChoices(choices).build())
        }
        return builder.build()
    }

    private fun openApp(notification: JSONObject, actionId: String?, mutability: Int): PendingIntent {
        val intent = answer(LiveActivity::class.java, notification, actionId)
            .putExtra(ROUTE, notification.text("route"))
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        return PendingIntent.getActivity(context, notification.getInt("id"), intent, mutability or PendingIntent.FLAG_UPDATE_CURRENT)
    }

    private fun sendAnswer(notification: JSONObject, actionId: String, mutability: Int): PendingIntent {
        val intent = answer(LiveNotificationReceiver::class.java, notification, actionId).addFlags(Intent.FLAG_RECEIVER_FOREGROUND)
        return PendingIntent.getBroadcast(context, notification.getInt("id"), intent, mutability or PendingIntent.FLAG_UPDATE_CURRENT)
    }

    private fun answer(target: Class<*>, notification: JSONObject, actionId: String?): Intent {
        val answer = JSONObject()
            .put("id", notification.getInt("id"))
            .put("actionId", actionId ?: JSONObject.NULL)
            .put("data", notification.opt("data") ?: JSONObject.NULL)
        return Intent(context, target).setIdentifier("watchious_answer_$actionId").putExtra(ANSWER, answer.toString())
    }

    companion object {
        const val FEATURE = "Notifications"
        private const val DEFAULT_CHANNEL = "watchious_notifications"
        private const val SUMMARY_TAG = "watchious_group:"
        private const val LONGEST_PICTURE_SIDE = 1024

        // Sends the app what the user did with a notification, if this is the intent of one: first the page to open, as a watch host does.
        fun receive(context: Context, intent: Intent): Boolean {
            val answer = JSONObject(intent.getStringExtra(ANSWER) ?: return false)
            val text = RemoteInput.getResultsFromIntent(intent)?.getCharSequence(TEXT)?.toString()
            LiveNotifications(context).hide(answer.getInt("id"))
            intent.getStringExtra(ROUTE)?.let { LiveInbox.add(JSONObject().put("route", it).toString()) }
            val response = JSONObject().put("notificationResponse", answer.put("text", text ?: JSONObject.NULL))
            LiveInbox.add(JSONObject().put("watch", response).toString())
            return true
        }

        private fun JSONArray.objects() = (0 until length()).map(::getJSONObject)

        private fun JSONObject.text(name: String) = if (isNull(name)) null else getString(name)
    }
}

// A notification's time has come, or the user chose an action that doesn't open the app.
class LiveNotificationReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        if (!LiveNotifications.receive(context, intent)) {
            LiveNotifications(context).showWaiting(intent.getIntExtra(ID, 0))
        }
    }
}
