package app.dayleaf.calendar

import java.time.*
import java.time.format.DateTimeFormatter


data class Event(val title:String, val start:Long, val end:Long, val all:Boolean,
                 val place:String="", val source:String="", val id:Long=0) {
    fun date(ms:Long=start) = Instant.ofEpochMilli(ms).atZone(if(all) ZoneOffset.UTC else ZoneId.systemDefault()).toLocalDate()
    fun time(ms:Long) = Instant.ofEpochMilli(ms).atZone(ZoneId.systemDefault()).format(DateTimeFormatter.ofPattern("HH:mm"))
}

fun Event.expiry(zone:ZoneId=ZoneId.systemDefault()) =
    if(all) date(end-1).plusDays(1).atStartOfDay(zone).toInstant().toEpochMilli() else end

fun Event.mergeKey()=copy(source="",id=0)

fun syncDue(now:Long,last:Long,failed:Boolean)=last<=0L || now<last || now-last>=(if(failed)300000L else 3600000L)

fun validEnd(start:Long,end:Long)=if(end>start)end else Math.addExact(start,1L)

fun LocalDate.midnight() = atStartOfDay(ZoneOffset.UTC).toInstant().toEpochMilli()

object Ical {
    // Unicode CLDR 47, territory 001. See assets/Unicode-LICENSE.txt.
    private val windowsZones by lazy {
        """AUS Central Standard Time|Australia/Darwin
AUS Eastern Standard Time|Australia/Sydney
Afghanistan Standard Time|Asia/Kabul
Alaskan Standard Time|America/Anchorage
Aleutian Standard Time|America/Adak
Altai Standard Time|Asia/Barnaul
Arab Standard Time|Asia/Riyadh
Arabian Standard Time|Asia/Dubai
Arabic Standard Time|Asia/Baghdad
Argentina Standard Time|America/Buenos_Aires
Astrakhan Standard Time|Europe/Astrakhan
Atlantic Standard Time|America/Halifax
Aus Central W. Standard Time|Australia/Eucla
Azerbaijan Standard Time|Asia/Baku
Azores Standard Time|Atlantic/Azores
Bahia Standard Time|America/Bahia
Bangladesh Standard Time|Asia/Dhaka
Belarus Standard Time|Europe/Minsk
Bougainville Standard Time|Pacific/Bougainville
Canada Central Standard Time|America/Regina
Cape Verde Standard Time|Atlantic/Cape_Verde
Caucasus Standard Time|Asia/Yerevan
Cen. Australia Standard Time|Australia/Adelaide
Central America Standard Time|America/Guatemala
Central Asia Standard Time|Asia/Bishkek
Central Brazilian Standard Time|America/Cuiaba
Central Europe Standard Time|Europe/Budapest
Central European Standard Time|Europe/Warsaw
Central Pacific Standard Time|Pacific/Guadalcanal
Central Standard Time|America/Chicago
Central Standard Time (Mexico)|America/Mexico_City
Chatham Islands Standard Time|Pacific/Chatham
China Standard Time|Asia/Shanghai
Cuba Standard Time|America/Havana
Dateline Standard Time|Etc/GMT+12
E. Africa Standard Time|Africa/Nairobi
E. Australia Standard Time|Australia/Brisbane
E. Europe Standard Time|Europe/Chisinau
E. South America Standard Time|America/Sao_Paulo
Easter Island Standard Time|Pacific/Easter
Eastern Standard Time|America/New_York
Eastern Standard Time (Mexico)|America/Cancun
Egypt Standard Time|Africa/Cairo
Ekaterinburg Standard Time|Asia/Yekaterinburg
FLE Standard Time|Europe/Kiev
Fiji Standard Time|Pacific/Fiji
GMT Standard Time|Europe/London
GTB Standard Time|Europe/Bucharest
Georgian Standard Time|Asia/Tbilisi
Greenland Standard Time|America/Godthab
Greenwich Standard Time|Atlantic/Reykjavik
Haiti Standard Time|America/Port-au-Prince
Hawaiian Standard Time|Pacific/Honolulu
India Standard Time|Asia/Calcutta
Iran Standard Time|Asia/Tehran
Israel Standard Time|Asia/Jerusalem
Jordan Standard Time|Asia/Amman
Kaliningrad Standard Time|Europe/Kaliningrad
Korea Standard Time|Asia/Seoul
Libya Standard Time|Africa/Tripoli
Line Islands Standard Time|Pacific/Kiritimati
Lord Howe Standard Time|Australia/Lord_Howe
Magadan Standard Time|Asia/Magadan
Magallanes Standard Time|America/Punta_Arenas
Marquesas Standard Time|Pacific/Marquesas
Mauritius Standard Time|Indian/Mauritius
Middle East Standard Time|Asia/Beirut
Montevideo Standard Time|America/Montevideo
Morocco Standard Time|Africa/Casablanca
Mountain Standard Time|America/Denver
Mountain Standard Time (Mexico)|America/Mazatlan
Myanmar Standard Time|Asia/Rangoon
N. Central Asia Standard Time|Asia/Novosibirsk
Namibia Standard Time|Africa/Windhoek
Nepal Standard Time|Asia/Katmandu
New Zealand Standard Time|Pacific/Auckland
Newfoundland Standard Time|America/St_Johns
Norfolk Standard Time|Pacific/Norfolk
North Asia East Standard Time|Asia/Irkutsk
North Asia Standard Time|Asia/Krasnoyarsk
North Korea Standard Time|Asia/Pyongyang
Omsk Standard Time|Asia/Omsk
Pacific SA Standard Time|America/Santiago
Pacific Standard Time|America/Los_Angeles
Pacific Standard Time (Mexico)|America/Tijuana
Pakistan Standard Time|Asia/Karachi
Paraguay Standard Time|America/Asuncion
Qyzylorda Standard Time|Asia/Qyzylorda
Romance Standard Time|Europe/Paris
Russia Time Zone 10|Asia/Srednekolymsk
Russia Time Zone 11|Asia/Kamchatka
Russia Time Zone 3|Europe/Samara
Russian Standard Time|Europe/Moscow
SA Eastern Standard Time|America/Cayenne
SA Pacific Standard Time|America/Bogota
SA Western Standard Time|America/La_Paz
SE Asia Standard Time|Asia/Bangkok
Saint Pierre Standard Time|America/Miquelon
Sakhalin Standard Time|Asia/Sakhalin
Samoa Standard Time|Pacific/Apia
Sao Tome Standard Time|Africa/Sao_Tome
Saratov Standard Time|Europe/Saratov
Singapore Standard Time|Asia/Singapore
South Africa Standard Time|Africa/Johannesburg
South Sudan Standard Time|Africa/Juba
Sri Lanka Standard Time|Asia/Colombo
Sudan Standard Time|Africa/Khartoum
Syria Standard Time|Asia/Damascus
Taipei Standard Time|Asia/Taipei
Tasmania Standard Time|Australia/Hobart
Tocantins Standard Time|America/Araguaina
Tokyo Standard Time|Asia/Tokyo
Tomsk Standard Time|Asia/Tomsk
Tonga Standard Time|Pacific/Tongatapu
Transbaikal Standard Time|Asia/Chita
Turkey Standard Time|Europe/Istanbul
Turks And Caicos Standard Time|America/Grand_Turk
US Eastern Standard Time|America/Indianapolis
US Mountain Standard Time|America/Phoenix
UTC|Etc/UTC
UTC+12|Etc/GMT-12
UTC+13|Etc/GMT-13
UTC-02|Etc/GMT+2
UTC-08|Etc/GMT+8
UTC-09|Etc/GMT+9
UTC-11|Etc/GMT+11
Ulaanbaatar Standard Time|Asia/Ulaanbaatar
Venezuela Standard Time|America/Caracas
Vladivostok Standard Time|Asia/Vladivostok
Volgograd Standard Time|Europe/Volgograd
W. Australia Standard Time|Australia/Perth
W. Central Africa Standard Time|Africa/Lagos
W. Europe Standard Time|Europe/Berlin
W. Mongolia Standard Time|Asia/Hovd
West Asia Standard Time|Asia/Tashkent
West Bank Standard Time|Asia/Hebron
West Pacific Standard Time|Pacific/Port_Moresby
Yakutsk Standard Time|Asia/Yakutsk
Yukon Standard Time|America/Whitehorse""".lines().associate { it.substringBefore('|') to it.substringAfter('|') }
    }
    private val tzParam=Regex("""(?:^|;)TZID=([^;]+)""",RegexOption.IGNORE_CASE)
    private val alarm=Regex("""(?ims)^BEGIN:VALARM[ \t]*\r?$.*?^END:VALARM[ \t]*\r?$""")
    private fun duration(s:String):Duration {
        val weeks=Regex("""\+?P(\d+)W""").matchEntire(s)
        return if(weeks==null) Duration.parse(s) else Duration.ofDays(Math.multiplyExact(weeks.groupValues[1].toLong(),7L))
    }
    private val clock = DateTimeFormatter.ofPattern("uuuuMMdd'T'HHmmss").withResolverStyle(java.time.format.ResolverStyle.STRICT)
    private fun stamp(line:String):ZonedDateTime {
        val value=line.substringAfter(':').trim()
        if(value.length==8) return LocalDate.parse(value,DateTimeFormatter.BASIC_ISO_DATE).atStartOfDay(ZoneOffset.UTC)
        val tz=tzParam.find(line.substringBefore(':'))?.groupValues?.get(1)?.trim('"').orEmpty()
        val zone=when {
            value.endsWith("Z") -> ZoneOffset.UTC
            tz.isEmpty() -> ZoneId.systemDefault()
            else -> ZoneId.of(windowsZones[tz] ?: tz)
        }
        val raw=value.removeSuffix("Z")
        return LocalDateTime.parse(if(raw.length==13) raw+"00" else raw,clock).atZone(zone)
    }
    private fun unescape(s:String)=Regex("""\\(.)""").replace(s) {
        when(val c=it.groupValues[1]) { "n","N" -> "\n"; else -> c }
    }
    fun parse(text:String,source:String):Pair<List<Event>,Int> {
        val items=mutableListOf<Event>()
        var skipped=0
        val overrides=mutableSetOf<Pair<String,Long>>()
        val parsed=mutableListOf<Map<String,List<String>>>()
        var inCalendar=false
        var complete=false
        var event:StringBuilder?=null
        val unfolded=text.removePrefix("\uFEFF").replace(Regex("\\r?\\n[ \\t]"),"")
        for(raw in unfolded.lineSequence()){
            val line=raw.trimEnd()
            when {
                line.equals("BEGIN:VCALENDAR",true)->{
                    require(!inCalendar)
                    inCalendar=true
                }
                line.equals("END:VCALENDAR",true)->{
                    require(inCalendar && event==null)
                    inCalendar=false
                    complete=true
                }
                line.equals("BEGIN:VEVENT",true)->{
                    require(inCalendar && event==null && parsed.size<10000)
                    event=StringBuilder()
                }
                line.equals("END:VEVENT",true)->{
                    val block=requireNotNull(event)
                    parsed.add(alarm.replace(block,"").lineSequence().filter { ':' in it }
                        .groupBy { it.substringBefore(':').substringBefore(';').uppercase() })
                    event=null
                }
                else->event?.appendLine(line)
            }
        }
        require(complete && !inCalendar && event==null){"无效的日历文件"}
        var budget=2000000
        for(p in parsed.sortedBy { "RECURRENCE-ID" !in it }) {
            fun field(k:String)=p[k]?.firstOrNull()?.substringAfter(':').orEmpty()
            val before=items.size
            try {
                val uid=field("UID").trim()
                val replacement=if(uid.isEmpty()) null else p["RECURRENCE-ID"]?.firstOrNull()?.let {
                    uid to stamp(it).toInstant().toEpochMilli()
                }
                if(field("STATUS").equals("CANCELLED",true)){
                    if(replacement!=null)overrides.add(replacement)
                    continue
                }
                val line=p.getValue("DTSTART").first()
                val start=stamp(line)
                val all=field("DTSTART").length==8
                val duration=when {
                    "DTEND" in p -> Duration.between(start,stamp(p.getValue("DTEND").first()))
                    "DURATION" in p -> duration(field("DURATION"))
                    all -> Duration.ofDays(1)
                    else -> Duration.ofMillis(1)
                }.toMillis().coerceAtLeast(1)
                val excluded=p["EXDATE"].orEmpty().flatMap { row ->
                    row.substringAfter(':').split(',').map { stamp(row.substringBefore(':')+":"+it).toInstant().toEpochMilli() }
                }.toSet()
                val title=unescape(field("SUMMARY")).ifBlank{"未命名日程"}
                val place=unescape(field("LOCATION"))
                fun add(z:ZonedDateTime) {
                    val ms=z.toInstant().toEpochMilli()
                    if(ms in excluded || ("RECURRENCE-ID" !in p && (uid to ms) in overrides)) return
                    items.add(Event(title,ms,Math.addExact(ms,duration),all,place,source))
                }
                if("RRULE" !in p) {
                    add(start)
                    if(replacement!=null)overrides.add(replacement)
                    continue
                }
                val rule=mutableMapOf<String,String>()
                for(token in p.getValue("RRULE").single().substringAfter(':').split(';')){
                    if(token.isBlank())continue
                    val pair=token.trim().split('=')
                    require(pair.size==2 && pair[1].isNotBlank())
                    val key=pair[0].uppercase()
                    require(key !in rule)
                    rule[key]=pair[1].uppercase()
                }
                val freq=rule["FREQ"]
                val interval=rule["INTERVAL"]?.toInt() ?: 1
                val max=rule["COUNT"]?.toInt() ?: Int.MAX_VALUE
                val limit=rule["UNTIL"]
                val lastDate=limit?.takeIf { it.length==8 }?.let { LocalDate.parse(it,DateTimeFormatter.BASIC_ISO_DATE) }
                val until=limit?.takeUnless { it.length==8 }?.let { stamp("UNTIL:"+it) }
                val from=start.toLocalDate()
                val days=rule["BYDAY"]?.split(',')
                val end=minOf(LocalDate.now().plusYears(3),lastDate ?: LocalDate.MAX)
                require(freq in setOf("DAILY","WEEKLY","MONTHLY","YEARLY") && interval>0 && max>0)
                require(rule.keys.all { it in setOf("FREQ","INTERVAL","COUNT","UNTIL","WKST","BYDAY") })
                require(days==null || (freq=="WEEKLY" && days.all { name -> DayOfWeek.values().any { it.name.take(2)==name } }))
                val first=DayOfWeek.values().first { it.name.take(2)==(rule["WKST"] ?: "MO") }
                val week=from.with(java.time.temporal.TemporalAdjusters.previousOrSame(first))
                val offsets=if(freq=="WEEKLY") (0..6).filter { k ->
                    val weekday=week.plusDays(k.toLong()).dayOfWeek
                    days?.contains(weekday.name.take(2)) ?: (weekday==from.dayOfWeek)
                } else listOf(0)
                var count=0
                var step=0L
                periods@ while(count<max) {
                    if(--budget<0 || items.size>50000) error("日程过多")
                    val base=when(freq){
                        "DAILY" -> from.plusDays(step)
                        "WEEKLY" -> week.plusWeeks(step)
                        "MONTHLY" -> from.plusMonths(step)
                        else -> from.plusYears(step)
                    }
                    if(base>end) break
                    step+=interval
                    if((freq=="MONTHLY"||freq=="YEARLY")&&base.dayOfMonth!=from.dayOfMonth)continue
                    for(k in offsets){
                        val date=base.plusDays(k.toLong())
                        if(date<from)continue
                        if(date>end || count>=max)break@periods
                        val current=date.atTime(start.toLocalTime()).atZone(start.zone)
                        if(until!=null && current.isAfter(until))break@periods
                        if(current.toLocalTime()!=start.toLocalTime())continue
                        add(current)
                        count++
                    }
                }
                if(replacement!=null)overrides.add(replacement)
            } catch(e:Exception) {
                while(items.size>before)items.removeAt(items.lastIndex)
                skipped++
            }
            require(budget>=0 && items.size<=50000)
        }
        require(items.isNotEmpty() || skipped==0){"日历格式暂不支持"}
        return items.sortedBy { it.start } to skipped
    }
}