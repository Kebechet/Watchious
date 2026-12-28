package com.kebechet.watchious.live

import android.content.Context
import android.hardware.Sensor
import android.hardware.SensorEvent
import android.hardware.SensorEventListener
import android.hardware.SensorManager

// The sensors by the names of their interfaces in C#, with the numbers that Watchious.Hosts.WearOS makes of Android's
// (WearOSSensors.cs), but the altimeter's is the air pressure, of which C# makes the height. Main thread, but for features.
internal class LiveSensors(context: Context, private val onReading: (String, DoubleArray) -> Unit) {
    private val manager = context.getSystemService(SensorManager::class.java)
    private val listeners = mutableMapOf<String, SensorEventListener>()

    val features: List<String> get() = TYPES.filterValues { types -> types.all { manager.getDefaultSensor(it) != null } }.keys.toList()

    fun start(name: String, speed: String) {
        stop(name)
        val sensors = TYPES[name].orEmpty().mapNotNull(manager::getDefaultSensor)
        val listener = object : SensorEventListener {
            private var firstCount: Double? = null
            private var gravity: DoubleArray? = null

            override fun onSensorChanged(event: SensorEvent) {
                read(event.sensor.type, event.values)?.let { onReading(name, it) }
            }

            override fun onAccuracyChanged(sensor: Sensor, accuracy: Int) = Unit

            private fun read(type: Int, values: FloatArray): DoubleArray? = when (type) {
                Sensor.TYPE_ACCELEROMETER -> axes(values) { it / SensorManager.GRAVITY_EARTH }
                Sensor.TYPE_ROTATION_VECTOR -> if (name == COMPASS) heading(values) else quaternion(values)
                Sensor.TYPE_PRESSURE -> doubleArrayOf(values[0].toDouble())
                Sensor.TYPE_STEP_COUNTER -> {
                    val count = values[0].toDouble()
                    val first = firstCount ?: count.also { firstCount = it }
                    doubleArrayOf(count - first)
                }
                // The next reading of the user's own movement takes it along.
                Sensor.TYPE_GRAVITY -> {
                    gravity = axes(values) { it / SensorManager.GRAVITY_EARTH }
                    null
                }
                Sensor.TYPE_LINEAR_ACCELERATION -> gravity?.plus(axes(values) { it / SensorManager.GRAVITY_EARTH })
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
        sensors.forEach { manager.registerListener(listener, it, delay) }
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
            "Accelerometer" to listOf(Sensor.TYPE_ACCELEROMETER),
            "Gyroscope" to listOf(Sensor.TYPE_GYROSCOPE),
            "Magnetometer" to listOf(Sensor.TYPE_MAGNETIC_FIELD),
            COMPASS to listOf(Sensor.TYPE_ROTATION_VECTOR),
            "Barometer" to listOf(Sensor.TYPE_PRESSURE),
            "Altimeter" to listOf(Sensor.TYPE_PRESSURE),
            "OrientationSensor" to listOf(Sensor.TYPE_ROTATION_VECTOR),
            "DeviceMotion" to listOf(Sensor.TYPE_GRAVITY, Sensor.TYPE_LINEAR_ACCELERATION),
            "Pedometer" to listOf(Sensor.TYPE_STEP_COUNTER),
        )
    }
}
