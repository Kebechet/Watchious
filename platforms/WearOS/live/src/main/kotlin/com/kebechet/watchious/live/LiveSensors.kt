package com.kebechet.watchious.live

import android.content.Context
import android.hardware.Sensor
import android.hardware.SensorEvent
import android.hardware.SensorEventListener
import android.hardware.SensorManager

// The sensors by the names of their interfaces in C#, with the numbers that Watchious.Hosts.WearOS makes of Android's
// (WearOSSensors.cs). Main thread, but for features.
internal class LiveSensors(context: Context, private val onReading: (String, DoubleArray) -> Unit) {
    private val manager = context.getSystemService(SensorManager::class.java)
    private val listeners = mutableMapOf<String, SensorEventListener>()

    val features: List<String> get() = TYPES.filterValues { manager.getDefaultSensor(it) != null }.keys.toList()

    fun start(name: String, speed: String) {
        stop(name)
        val type = TYPES[name] ?: return
        val sensor = manager.getDefaultSensor(type) ?: return
        val listener = object : SensorEventListener {
            private var firstCount: Double? = null

            override fun onSensorChanged(event: SensorEvent) = onReading(name, read(event.values))

            override fun onAccuracyChanged(sensor: Sensor, accuracy: Int) = Unit

            private fun read(values: FloatArray): DoubleArray = when (type) {
                Sensor.TYPE_ACCELEROMETER -> axes(values) { it / SensorManager.GRAVITY_EARTH }
                Sensor.TYPE_ROTATION_VECTOR -> if (name == COMPASS) heading(values) else quaternion(values)
                Sensor.TYPE_PRESSURE -> doubleArrayOf(values[0].toDouble())
                Sensor.TYPE_STEP_COUNTER -> {
                    val count = values[0].toDouble()
                    val first = firstCount ?: count.also { firstCount = it }
                    doubleArrayOf(count - first)
                }
                else -> axes(values) { it }
            }
        }
        val delay = when (speed) {
            "UI" -> SensorManager.SENSOR_DELAY_UI
            "Game" -> SensorManager.SENSOR_DELAY_GAME
            "Fastest" -> SensorManager.SENSOR_DELAY_FASTEST
            else -> SensorManager.SENSOR_DELAY_NORMAL
        }
        listeners[name] = listener
        manager.registerListener(listener, sensor, delay)
    }

    fun stop(name: String) {
        listeners.remove(name)?.let(manager::unregisterListener)
    }

    fun stopAll() {
        listeners.values.forEach(manager::unregisterListener)
        listeners.clear()
    }

    private fun axes(values: FloatArray, convert: (Float) -> Float) = DoubleArray(3) { convert(values[it]).toDouble() }

    private fun heading(values: FloatArray): DoubleArray {
        val rotation = FloatArray(9)
        SensorManager.getRotationMatrixFromVector(rotation, values)
        val azimuth = SensorManager.getOrientation(rotation, FloatArray(3))[0]
        return doubleArrayOf((Math.toDegrees(azimuth.toDouble()) + 360) % 360)
    }

    // Android's has w first.
    private fun quaternion(values: FloatArray): DoubleArray {
        val quaternion = FloatArray(4)
        SensorManager.getQuaternionFromVector(quaternion, values)
        return DoubleArray(4) { quaternion[(it + 1) % 4].toDouble() }
    }

    private companion object {
        const val COMPASS = "Compass"

        val TYPES = mapOf(
            "Accelerometer" to Sensor.TYPE_ACCELEROMETER,
            "Gyroscope" to Sensor.TYPE_GYROSCOPE,
            "Magnetometer" to Sensor.TYPE_MAGNETIC_FIELD,
            COMPASS to Sensor.TYPE_ROTATION_VECTOR,
            "Barometer" to Sensor.TYPE_PRESSURE,
            "OrientationSensor" to Sensor.TYPE_ROTATION_VECTOR,
            "Pedometer" to Sensor.TYPE_STEP_COUNTER,
        )
    }
}
