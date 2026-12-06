package __HRM_ANDROID_PACKAGE__

import android.app.Activity
import android.content.Intent
import com.facebook.react.ReactPackage
import com.facebook.react.bridge.BaseActivityEventListener
import com.facebook.react.bridge.NativeModule
import com.facebook.react.bridge.Promise
import com.facebook.react.bridge.ReactApplicationContext
import com.facebook.react.bridge.ReactContextBaseJavaModule
import com.facebook.react.bridge.ReactMethod
import com.facebook.react.bridge.UiThreadUtil
import com.facebook.react.uimanager.ViewManager

class HrmCsvDocumentPackage : ReactPackage {
    override fun createNativeModules(context: ReactApplicationContext): List<NativeModule> =
        listOf(HrmCsvDocumentModule(context))

    override fun createViewManagers(context: ReactApplicationContext): List<ViewManager<*, *>> = emptyList()
}

private class HrmCsvDocumentModule(private val context: ReactApplicationContext) : ReactContextBaseJavaModule(context) {
    private data class SaveRequest(val csv: String, val promise: Promise)

    private var pending: SaveRequest? = null
    private val listener = object : BaseActivityEventListener() {
        override fun onActivityResult(activity: Activity, requestCode: Int, resultCode: Int, data: Intent?) {
            if (requestCode != 4391) return
            val request = pending ?: return
            pending = null
            val target = data?.data
            if (resultCode != Activity.RESULT_OK || target == null) {
                request.promise.resolve(false)
                return
            }
            Thread {
                try {
                    val stream = context.contentResolver.openOutputStream(target, "wt")
                        ?: throw IllegalStateException("Document writer unavailable")
                    stream.bufferedWriter(Charsets.UTF_8).use { writer ->
                        if (!request.csv.startsWith('\uFEFF')) writer.write("\uFEFF")
                        writer.write(request.csv)
                    }
                    request.promise.resolve(true)
                } catch (error: Exception) {
                    request.promise.reject("csv.write_failed", error)
                }
            }.start()
        }
    }

    init {
        context.addActivityEventListener(listener)
    }

    override fun getName() = "HrmCsvDocument"

    @ReactMethod
    fun save(fileName: String, csv: String, promise: Promise) {
        if (!Regex("lich-su-luong-windows(-[0-9]{4}-[0-9]{2})?\\.csv").matches(fileName) || csv.length > 2_000_000) {
            promise.reject("csv.invalid", "Invalid archive document")
            return
        }
        UiThreadUtil.runOnUiThread {
            val activity = currentActivity
            if (activity == null || pending != null) {
                promise.reject("csv.unavailable", "Document picker unavailable")
                return@runOnUiThread
            }
            pending = SaveRequest(csv, promise)
            try {
                activity.startActivityForResult(Intent(Intent.ACTION_CREATE_DOCUMENT).apply {
                    addCategory(Intent.CATEGORY_OPENABLE)
                    type = "text/csv"
                    putExtra(Intent.EXTRA_TITLE, fileName)
                }, 4391)
            } catch (error: Exception) {
                pending = null
                promise.reject("csv.picker_failed", error)
            }
        }
    }

    override fun invalidate() {
        context.removeActivityEventListener(listener)
        super.invalidate()
    }
}
