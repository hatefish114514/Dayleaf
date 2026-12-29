import app.dayleaf.calendar.*
import java.time.*
fun main(){
 check(!syncDue(300000,1,true)&&syncDue(300001,1,true))
 check(!syncDue(3600000,1,false)&&syncDue(3600001,1,false))
 check(syncDue(1,2,true)&&syncDue(1,0,false))
 val d=LocalDate.of(2026,6,1)
 val event=Event("A",d.midnight(),d.plusDays(1).midnight(),true,"X")
 check(event.expiry(ZoneId.of("Asia/Shanghai"))==Instant.parse("2026-06-01T16:00:00Z").toEpochMilli())
 check(event.expiry(ZoneId.of("America/New_York"))==Instant.parse("2026-06-02T04:00:00Z").toEpochMilli())
 check(event.mergeKey()!=event.copy(place="Y").mergeKey())
 check(event.mergeKey()==event.copy(source="system",id=7).mergeKey())
 val sample="""BEGIN:VCALENDAR
BEGIN:VEVENT
UID:week
DTSTART;TZID=Asia/Shanghai:20260601T093000
DTEND;TZID=Asia/Shanghai:20260601T103000
RRULE:FREQ=WEEKLY;BYDAY=MO,WE;COUNT=5
EXDATE;TZID=Asia/Shanghai:20260603T093000
SUMMARY:Hello
  world
END:VEVENT
BEGIN:VEVENT
DTSTART;VALUE=DATE:20260610
DTEND;VALUE=DATE:20260612
SUMMARY:All day
END:VEVENT
BEGIN:VEVENT
DTSTART:20260601T151000Z
DTEND:20260601T165000Z
SUMMARY:Overnight
END:VEVENT
END:VCALENDAR"""
 val (events,skip)=Ical.parse(sample,"test")
 check(skip==0 && events.size==6)
 check(events[0].title=="Hello world")
 check(events.first().start==Instant.parse("2026-06-01T01:30:00Z").toEpochMilli())
 check(events.none{it.start==Instant.parse("2026-06-03T01:30:00Z").toEpochMilli()})
 val overnight=events.first{it.title=="Overnight"}
 check(overnight.date()==Instant.parse("2026-06-01T15:10:00Z").atZone(ZoneId.systemDefault()).toLocalDate())
 val midnight=LocalDate.of(2026,6,2).atStartOfDay(ZoneId.systemDefault()).toInstant().toEpochMilli()
 val zero=Event("zero",midnight,validEnd(midnight,midnight),false)
 check(zero.date(zero.end-1)==zero.date())
 check(zero.date(midnight-1)!=zero.date())
 val all=events.first{it.all}
 check(all.date(all.end-1).dayOfMonth==11)
 check(runCatching{Ical.parse("login page","test")}.isFailure)
 fun parse(body:String)=Ical.parse("BEGIN:VCALENDAR\n"+body+"END:VCALENDAR","test")
 fun event(body:String)="BEGIN:VEVENT\n"+body+"\nEND:VEVENT\n"
 val alarm=event("BEGIN:VALARM\nSUMMARY:alarm\nEND:VALARM\nDTSTART;TZID=Tokyo Standard Time:20260601T090000  \nSUMMARY:correct\nDURATION:P1W\nRRULE:FREQ=WEEKLY;COUNT=2;")
 val (ok,bad)=parse(alarm+event("DTSTART;TZID=Unknown/Mars:20260505T090000"))
 check(bad==1 && ok.size==2 && ok.first().title=="correct")
 check(ok.first().start==Instant.parse("2026-06-01T00:00:00Z").toEpochMilli())
 check(ok.all{it.end-it.start==7*86400000L})
 val years=parse(event("DTSTART;VALUE=DATE:19800229\nRRULE:FREQ=YEARLY;COUNT=3").repeat(150))
 check(years.second==0 && years.first.size==450 && years.first.last().date().year==1988)
 val old=parse(event("DTSTART;VALUE=DATE:19800101\nRRULE:FREQ=YEARLY").repeat(150))
 check(old.second==0 && old.first.size>6000)
 val months=parse(event("DTSTART;VALUE=DATE:20000131\nRRULE:FREQ=MONTHLY;COUNT=3"))
 check(months.first.map{it.date().monthValue}==listOf(1,3,5))
 val weekly=event("UID:w\nDTSTART;TZID=Eastern Standard Time:20260601T230000\nRRULE:FREQ=WEEKLY;BYDAY=MO,WE,FR;UNTIL=20260605;")
 val moved=event("UID:w\nRECURRENCE-ID;TZID=Eastern Standard Time:20260603T230000\nDTSTART;TZID=Eastern Standard Time:20260604T230000")
 val r=parse(weekly+moved)
 check(r.second==0 && r.first.map{Instant.ofEpochMilli(it.start).toString()}==listOf("2026-06-02T03:00:00Z","2026-06-05T03:00:00Z","2026-06-06T03:00:00Z"))
 val invalidMove=parse(weekly+moved.replace("DTSTART;TZID=Eastern Standard Time","DTSTART;TZID=Unknown/Mars"))
 check(invalidMove.first.size==3 && invalidMove.second==1)
 val cancel=event("UID:w\nRECURRENCE-ID;TZID=Eastern Standard Time:20260603T230000\nSTATUS:CANCELLED")
 check(parse(weekly+cancel).first.size==2)
 val noUid=event("DTSTART:20260601T090000\nSUMMARY:keep")
 val noUidCancel=event("RECURRENCE-ID:20260601T090000\nSTATUS:CANCELLED")
 val noUidMove=event("RECURRENCE-ID:20260601T090000\nDTSTART:20260602T090000\nSUMMARY:other")
 val invalidCounts=listOf(0,-1).joinToString("") { event("DTSTART:20260601T090000\nRRULE:FREQ=DAILY;COUNT=$it") }
 val (kept,rejected)=parse(noUid+noUidCancel+noUidMove+invalidCounts)
 check(kept.map { it.title }==listOf("keep","other") && rejected==2) { "kept="+kept.map{it.title}+", skipped=$rejected" }
 val invalidRules=listOf("DAILY;BYDAY=MO,TU,WE,TH,FR","MONTHLY;BYDAY=2MO","MONTHLY;BYMONTHDAY=1","YEARLY;BYMONTH=3")
 check(parse(noUid+invalidRules.joinToString("") { event("DTSTART:20260601T090000\nRRULE:FREQ=$it") }).second==invalidRules.size)
 check(parse(event("DTSTART:20260601T090000\nSUMMARY:A\\NB\\nC\\,D\\;E\\\\nF\\\\G")).first.single().title=="A\nB\nC,D;E\\nF\\G")
 val literal="会议 BEGIN:VEVENT 与 END:VEVENT"
 val lower="begin:vcalendar\r\nbegin:vevent\r\ndtstart;tzid=Asia/Tokyo:20260601T090000\r\nsummary:$literal\r\nend:vevent\r\nend:vcalendar"
 val instant=Ical.parse(lower,"test").first.single()
 check(instant.title==literal && instant.start==Instant.parse("2026-06-01T00:00:00Z").toEpochMilli())
 check(instant.end-instant.start==1L)
 val fullDay=parse(event("DTSTART;VALUE=DATE:20260610")).first.single()
 check(fullDay.end-fullDay.start==86400000L)
 check(parse("").first.isEmpty())
 check(runCatching{parse("BEGIN:VEVENT\nDTSTART:20260601T090000\n")}.isFailure)
 check(runCatching{parse("END:VEVENT\n")}.isFailure)
 val duplicates=listOf("FREQ=DAILY;COUNT=1;COUNT=5","freq=daily;count=1;COUNT=5","FREQ=DAILY\nRRULE:FREQ=WEEKLY")
 val mixed=parse(noUid+duplicates.joinToString(""){ event("DTSTART:20260601T090000\nRRULE:$it") })
 check(mixed.first.single().title=="keep" && mixed.second==3)
 check(parse(event("dtstart:20260601T090000\nrrule:freq=daily;count=2;")).first.size==2)
 println("ICS checks passed "+ZoneId.systemDefault())
}