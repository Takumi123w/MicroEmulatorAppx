package com.test.j2me

import android.content.Context
import android.graphics.Bitmap
import android.graphics.Matrix
import android.os.Handler
import android.os.Looper
import android.view.Surface
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.core.content.ContextCompat
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.LifecycleRegistry
import org.microemu.android.media.CameraPreview
import java.util.concurrent.Executors

/**
 * Live back camera for the J2ME game. CameraX delivers each frame, the frame is turned into an upright
 * Bitmap and handed to CameraPreview, which draws it into the game canvas.
 */
object CameraXFeed {

    private class FeedOwner : LifecycleOwner {
        val registry = LifecycleRegistry(this)
        override val lifecycle: Lifecycle
            get() = registry
    }

    private val main = Handler(Looper.getMainLooper())
    private val analysisExecutor = Executors.newSingleThreadExecutor()
    private var owner: FeedOwner? = null
    private var provider: ProcessCameraProvider? = null

    @JvmStatic
    fun start(context: Context) {
        println("[IDE] camera build: CameraX feed (Kotlin) start requested")
        main.post {
            try {
                val future = ProcessCameraProvider.getInstance(context)
                future.addListener({
                    try {
                        val cameras = future.get()
                        provider = cameras
                        cameras.unbindAll()

                        val feedOwner = FeedOwner()
                        feedOwner.registry.handleLifecycleEvent(Lifecycle.Event.ON_CREATE)
                        feedOwner.registry.handleLifecycleEvent(Lifecycle.Event.ON_START)
                        feedOwner.registry.handleLifecycleEvent(Lifecycle.Event.ON_RESUME)
                        owner = feedOwner

                        val analysis = ImageAnalysis.Builder()
                            .setTargetRotation(Surface.ROTATION_0)
                            .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                            .setOutputImageFormat(ImageAnalysis.OUTPUT_IMAGE_FORMAT_RGBA_8888)
                            .build()
                        analysis.setAnalyzer(analysisExecutor) { image -> onImage(image) }

                        cameras.bindToLifecycle(feedOwner, CameraSelector.DEFAULT_BACK_CAMERA, analysis)
                        println("[IDE] camera (CameraX) started")
                    } catch (e: Exception) {
                        println("[IDE] camera (CameraX) failed: $e")
                    }
                }, ContextCompat.getMainExecutor(context))
            } catch (e: Exception) {
                println("[IDE] camera (CameraX) failed: $e")
            }
        }
    }

    @JvmStatic
    fun stop() {
        main.post {
            try {
                provider?.unbindAll()
            } catch (e: Exception) {
                println("[IDE] camera (CameraX) stop failed: $e")
            }
            owner = null
        }
    }

    private fun onImage(image: ImageProxy) {
        try {
            val plane = image.planes[0]
            val width = image.width
            val height = image.height
            // rows can be padded, so the bitmap is as wide as one row of pixels, then cropped
            val rowPixels = plane.rowStride / plane.pixelStride
            val raw = Bitmap.createBitmap(rowPixels, height, Bitmap.Config.ARGB_8888)
            plane.buffer.rewind()
            raw.copyPixelsFromBuffer(plane.buffer)
            var frame = Bitmap.createBitmap(raw, 0, 0, width, height)

            val rotation = image.imageInfo.rotationDegrees
            if (rotation != 0) {
                val matrix = Matrix()
                matrix.postRotate(rotation.toFloat())
                frame = Bitmap.createBitmap(frame, 0, 0, frame.width, frame.height, matrix, true)
            }
            CameraPreview.setFrame(frame)
        } catch (e: Exception) {
            println("[IDE] camera frame failed: $e")
        } finally {
            image.close()
        }
    }
}
