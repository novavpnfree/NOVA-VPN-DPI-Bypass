package com.novavpn.dpi

import android.app.Activity
import android.content.Intent
import android.graphics.Color
import android.graphics.Typeface
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.Gravity
import android.view.View
import android.widget.AdapterView
import android.widget.ArrayAdapter
import android.widget.Button
import android.widget.CheckBox
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.ScrollView
import android.widget.Spinner
import android.widget.TextView
import android.widget.Toast
import java.net.HttpURLConnection
import java.net.InetAddress
import java.net.URL
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.concurrent.Executors
import org.json.JSONArray
import org.json.JSONObject

private data class NovaService(val id: String, val name: String, val domains: List<String>)

private data class DomainResult(
    val domain: String,
    val dnsOk: Boolean,
    val addresses: List<String>,
    val httpCode: Int?,
    val latencyMs: Long?,
    val detail: String
) {
    val httpsOk: Boolean get() = httpCode != null && httpCode in 200..499
}

private data class ServiceResult(val service: String, val domains: List<DomainResult>) {
    val dnsPassed: Int get() = domains.count { it.dnsOk }
    val httpsPassed: Int get() = domains.count { it.httpsOk }
    val averageMs: Long?
        get() {
            val values = domains.mapNotNull { it.latencyMs }
            return if (values.isEmpty()) null else values.average().toLong()
        }
}

class MainActivity : Activity() {
    private val purple = Color.rgb(138, 108, 255)
    private val backgroundColor = Color.rgb(9, 8, 18)
    private val panelColor = Color.rgb(20, 19, 33)
    private val mutedColor = Color.rgb(166, 160, 188)
    private val successColor = Color.rgb(91, 218, 160)
    private val errorColor = Color.rgb(255, 119, 133)

    private val mainHandler = Handler(Looper.getMainLooper())
    private val networkExecutor = Executors.newFixedThreadPool(8)
    private val workExecutor = Executors.newSingleThreadExecutor()

    private lateinit var providerSpinner: Spinner
    private lateinit var customProvider: EditText
    private lateinit var serviceChecks: Map<String, CheckBox>
    private lateinit var runButton: Button
    private lateinit var exportButton: Button
    private lateinit var progress: ProgressBar
    private lateinit var status: TextView
    private lateinit var summary: TextView
    private lateinit var resultsContainer: LinearLayout

    private var lastResults: List<ServiceResult> = emptyList()
    private var lastProvider: String = "Не выбран"
    private var running = false

    private val services = listOf(
        NovaService("youtube", "YouTube", listOf("youtube.com", "youtu.be", "googlevideo.com", "ytimg.com", "youtubei.googleapis.com", "youtube.googleapis.com")),
        NovaService("telegram", "Telegram", listOf("telegram.org", "t.me", "telegra.ph", "telegram.me", "telegram.dog", "web.telegram.org")),
        NovaService("discord", "Discord", listOf("discord.com", "discord.gg", "discord.media", "discordapp.com", "discordapp.net", "discordcdn.com")),
        NovaService("google", "Google", listOf("google.com", "googleapis.com", "gstatic.com")),
        NovaService("whatsapp", "WhatsApp", listOf("whatsapp.com", "whatsapp.net")),
        NovaService("tiktok", "TikTok", listOf("tiktok.com", "tiktokcdn.com", "tiktokv.com")),
        NovaService("roblox", "Roblox", listOf("roblox.com", "rbxcdn.com")),
        NovaService("steam", "Steam", listOf("steampowered.com", "steamcommunity.com", "steamstatic.com"))
    )

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = backgroundColor
        window.navigationBarColor = backgroundColor
        buildUi()
    }

    private fun buildUi() {
        val scroll = ScrollView(this).apply {
            setBackgroundColor(backgroundColor)
            isFillViewport = true
        }
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(18), dp(22), dp(18), dp(24))
        }
        scroll.addView(root)
        setContentView(scroll)

        val brandRow = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
        }
        val logo = TextView(this).apply {
            text = "N"
            textSize = 27f
            setTextColor(Color.WHITE)
            gravity = Gravity.CENTER
            typeface = Typeface.DEFAULT_BOLD
            setBackgroundColor(purple)
            layoutParams = LinearLayout.LayoutParams(dp(48), dp(48)).apply { rightMargin = dp(12) }
        }
        brandRow.addView(logo)

        val brandText = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        brandText.addView(text("NOVA VPN", 20f, Color.WHITE, true))
        brandText.addView(text("DPI BYPASS · ANDROID APP", 10f, mutedColor))
        brandRow.addView(brandText)
        root.addView(brandRow)

        root.addView(text("ПРОВЕРКА СОЕДИНЕНИЯ", 11f, purple, true).apply {
            setPadding(0, dp(24), 0, dp(5))
        })
        root.addView(text("Проверь доступность выбранных сервисов через текущее подключение.", 14f, mutedColor))

        val providerPanel = panel()
        providerPanel.addView(sectionTitle("Интернет-провайдер"))
        providerSpinner = Spinner(this).apply {
            adapter = ArrayAdapter(
                this@MainActivity,
                android.R.layout.simple_spinner_dropdown_item,
                listOf("Не выбран", "Ростелеком", "МТС", "Билайн", "МегаФон", "Т2", "Дом.ру", "МГТС", "Yota", "Уфанет", "ТТК", "Другой")
            )
        }
        providerPanel.addView(providerSpinner)

        customProvider = EditText(this).apply {
            hint = "Название провайдера"
            setSingleLine(true)
            visibility = View.GONE
            setTextColor(Color.WHITE)
            setHintTextColor(mutedColor)
            setBackgroundColor(Color.rgb(14, 13, 23))
        }
        providerPanel.addView(customProvider, matchWidth())
        providerSpinner.onItemSelectedListener = object : AdapterView.OnItemSelectedListener {
            override fun onNothingSelected(parent: AdapterView<*>?) = Unit
            override fun onItemSelected(parent: AdapterView<*>?, view: View?, position: Int, id: Long) {
                customProvider.visibility = if (position == 11) View.VISIBLE else View.GONE
            }
        }
        root.addView(providerPanel)

        val servicesPanel = panel()
        servicesPanel.addView(sectionTitle("Выбери сервисы"))
        val checkMap = linkedMapOf<String, CheckBox>()
        services.forEach { service ->
            val check = CheckBox(this).apply {
                text = service.name
                textSize = 14f
                setTextColor(Color.WHITE)
                buttonTintList = android.content.res.ColorStateList.valueOf(purple)
                isChecked = service.id in listOf("youtube", "telegram", "discord")
                setPadding(0, dp(5), 0, dp(5))
            }
            checkMap[service.id] = check
            servicesPanel.addView(check)
        }
        serviceChecks = checkMap
        root.addView(servicesPanel)

        val statusPanel = panel()
        statusPanel.addView(sectionTitle("Состояние сети"))
        status = text("Готово к проверке", 13f, mutedColor, true)
        statusPanel.addView(status)
        progress = ProgressBar(this, null, android.R.attr.progressBarStyleHorizontal).apply {
            max = 100
            progress = 0
            progressTintList = android.content.res.ColorStateList.valueOf(purple)
        }
        statusPanel.addView(progress, matchWidth().apply {
            topMargin = dp(12)
            bottomMargin = dp(12)
        })
        summary = text("Выбери сервисы и нажми кнопку ниже.", 12f, Color.WHITE)
        statusPanel.addView(summary)
        root.addView(statusPanel)

        runButton = button("ПРОВЕРИТЬ СОЕДИНЕНИЕ", purple)
        runButton.setOnClickListener { startChecks() }
        root.addView(runButton)

        exportButton = button("ЭКСПОРТИРОВАТЬ ОТЧЁТ", Color.rgb(48, 39, 73)).apply {
            isEnabled = false
            setOnClickListener { exportReport() }
        }
        root.addView(exportButton)

        val resultsPanel = panel()
        resultsPanel.addView(sectionTitle("Результаты проверки"))
        resultsContainer = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        resultsPanel.addView(resultsContainer)
        root.addView(resultsPanel)

        val note = panel()
        note.addView(text(
            "NOVA выполняет локальную диагностику DNS и HTTPS. Приложение не создаёт VPN-туннель, не меняет настройки сети и не устанавливает сетевые драйверы.",
            11f, mutedColor
        ))
        root.addView(note)
        root.addView(text("NOVA VPN · BETA 0.1.0 · ANDROID 7+", 10f, mutedColor).apply {
            gravity = Gravity.CENTER
            setPadding(0, dp(16), 0, 0)
        })
    }

    private fun startChecks() {
        if (running) return
        val selected = services.filter { serviceChecks[it.id]?.isChecked == true }
        if (selected.isEmpty()) {
            Toast.makeText(this, "Выбери хотя бы один сервис.", Toast.LENGTH_SHORT).show()
            return
        }

        running = true
        runButton.isEnabled = false
        exportButton.isEnabled = false
        resultsContainer.removeAllViews()
        progress.progress = 0
        status.text = "Проверка начинается…"
        lastProvider = when (providerSpinner.selectedItemPosition) {
            11 -> customProvider.text.toString().trim().ifBlank { "Другой провайдер" }
            else -> providerSpinner.selectedItem?.toString() ?: "Не выбран"
        }

        workExecutor.execute {
            val output = mutableListOf<ServiceResult>()
            selected.forEachIndexed { index, service ->
                mainHandler.post { status.text = "Проверяю ${service.name}…" }

                val futures = service.domains.map { domain ->
                    networkExecutor.submit<DomainResult> { probeDomain(domain) }
                }
                val domainResults = futures.map { it.get() }
                val result = ServiceResult(service.name, domainResults)
                output.add(result)

                mainHandler.post {
                    addServiceResult(result)
                    progress.progress = ((index + 1) * 100) / selected.size
                    status.text = "Проверено ${index + 1} из ${selected.size}"
                }
            }

            val all = output.flatMap { it.domains }
            val dnsOk = all.count { it.dnsOk }
            val httpsOk = all.count { it.httpsOk }
            val times = all.mapNotNull { it.latencyMs }
            val avg = if (times.isEmpty()) "—" else "${times.average().toLong()} мс"

            mainHandler.post {
                lastResults = output.toList()
                summary.text = "DNS: $dnsOk/${all.size} · HTTPS: $httpsOk/${all.size} · Среднее время: $avg"
                status.text = "Проверка завершена"
                exportButton.isEnabled = true
                runButton.isEnabled = true
                running = false
            }
        }
    }

    private fun probeDomain(domain: String): DomainResult {
        val addresses = try {
            InetAddress.getAllByName(domain).mapNotNull { it.hostAddress }.distinct()
        } catch (ex: Exception) {
            return DomainResult(domain, false, emptyList(), null, null, "DNS: ${ex.javaClass.simpleName}")
        }

        val started = System.nanoTime()
        var connection: HttpURLConnection? = null
        return try {
            connection = (URL("https://$domain/").openConnection() as HttpURLConnection).apply {
                requestMethod = "GET"
                connectTimeout = 5000
                readTimeout = 5000
                instanceFollowRedirects = true
                setRequestProperty("User-Agent", "Mozilla/5.0 NOVA-Network-Diagnostics/0.1")
            }
            val code = connection.responseCode
            val elapsed = (System.nanoTime() - started) / 1_000_000
            DomainResult(domain, true, addresses, code, elapsed, "HTTP $code")
        } catch (ex: Exception) {
            val elapsed = (System.nanoTime() - started) / 1_000_000
            DomainResult(domain, true, addresses, null, elapsed, ex.javaClass.simpleName)
        } finally {
            connection?.disconnect()
        }
    }

    private fun addServiceResult(result: ServiceResult) {
        val card = panel()
        card.addView(text(result.service, 15f, Color.WHITE, true))
        card.addView(text(
            "DNS ${result.dnsPassed}/${result.domains.size}  ·  HTTPS ${result.httpsPassed}/${result.domains.size}  ·  ${result.averageMs?.let { "$it мс" } ?: "—"}",
            12f, if (result.httpsPassed > 0) successColor else errorColor
        ))
        result.domains.forEach { domain ->
            val code = domain.httpCode?.let { "HTTP $it" } ?: "Нет HTTPS-ответа"
            card.addView(text(
                "${domain.domain}\nDNS: ${if (domain.dnsOk) domain.addresses.joinToString() else "ошибка"} · $code · ${domain.latencyMs?.let { "$it мс" } ?: "—"}",
                11f, mutedColor
            ).apply { setPadding(0, dp(5), 0, dp(5)) })
        }
        resultsContainer.addView(card)
    }

    private fun exportReport() {
        if (lastResults.isEmpty()) return
        val intent = Intent(Intent.ACTION_CREATE_DOCUMENT).apply {
            addCategory(Intent.CATEGORY_OPENABLE)
            type = "application/json"
            putExtra(Intent.EXTRA_TITLE, "NOVA-NETWORK-REPORT.json")
        }
        startActivityForResult(intent, 5001)
    }

    @Deprecated("Use Activity Result APIs in a future release")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode != 5001 || resultCode != RESULT_OK || data?.data == null) return
        try {
            val report = JSONObject()
            report.put("app", "NOVA VPN DPI BYPASS")
            report.put("version", "0.1.0")
            report.put("provider", lastProvider)
            report.put("checkedAt", SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ssXXX", Locale.US).format(Date()))
            val serviceArray = JSONArray()
            lastResults.forEach { service ->
                val item = JSONObject()
                item.put("service", service.service)
                val domains = JSONArray()
                service.domains.forEach { domain ->
                    val row = JSONObject()
                    row.put("domain", domain.domain)
                    row.put("dnsOk", domain.dnsOk)
                    row.put("addresses", JSONArray(domain.addresses))
                    row.put("httpStatus", domain.httpCode ?: JSONObject.NULL)
                    row.put("latencyMs", domain.latencyMs ?: JSONObject.NULL)
                    row.put("detail", domain.detail)
                    domains.put(row)
                }
                item.put("domains", domains)
                serviceArray.put(item)
            }
            report.put("results", serviceArray)
            contentResolver.openOutputStream(data.data!!)?.use { stream ->
                stream.write(report.toString(2).toByteArray(Charsets.UTF_8))
            } ?: throw IllegalStateException("Не удалось открыть выбранный файл.")
            Toast.makeText(this, "Отчёт сохранён.", Toast.LENGTH_SHORT).show()
        } catch (ex: Exception) {
            Toast.makeText(this, "Ошибка экспорта: ${ex.message}", Toast.LENGTH_LONG).show()
        }
    }

    private fun panel(): LinearLayout = LinearLayout(this).apply {
        orientation = LinearLayout.VERTICAL
        setPadding(dp(15), dp(14), dp(15), dp(14))
        setBackgroundColor(panelColor)
        val params = LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            LinearLayout.LayoutParams.WRAP_CONTENT
        )
        params.topMargin = dp(12)
        layoutParams = params
    }

    private fun sectionTitle(value: String): TextView =
        text(value, 15f, Color.WHITE, true).apply {
            setPadding(0, 0, 0, dp(9))
        }

    private fun text(value: String, size: Float, color: Int, bold: Boolean = false): TextView =
        TextView(this).apply {
            text = value
            textSize = size
            setTextColor(color)
            if (bold) typeface = Typeface.DEFAULT_BOLD
            setPadding(0, dp(3), 0, dp(3))
        }

    private fun button(value: String, color: Int): Button =
        Button(this).apply {
            text = value
            setTextColor(Color.WHITE)
            textSize = 12f
            isAllCaps = false
            setBackgroundColor(color)
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                dp(50)
            )
            params.topMargin = dp(10)
            layoutParams = params
        }

    private fun matchWidth(): LinearLayout.LayoutParams =
        LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            LinearLayout.LayoutParams.WRAP_CONTENT
        )

    private fun dp(value: Int): Int =
        (value * resources.displayMetrics.density).toInt()

    override fun onDestroy() {
        workExecutor.shutdownNow()
        networkExecutor.shutdownNow()
        super.onDestroy()
    }
}
