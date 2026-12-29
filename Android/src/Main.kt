package app.dayleaf.calendar

import android.app.*
import android.app.job.*
import android.content.*
import android.graphics.*
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Bundle
import android.provider.CalendarContract
import android.view.*
import android.widget.*
import java.time.*
import java.net.URL
import javax.net.ssl.HttpsURLConnection
import org.json.JSONArray
import org.json.JSONObject
import java.util.concurrent.Executors
import java.util.concurrent.ConcurrentHashMap

class Main:Activity() {
    private val palette=intArrayOf(0xff24604e.toInt(),0xff3f689f.toInt(),0xff785592.toInt(),0xffa74b60.toInt(),0xffa35a27.toInt())
    private var pine=0xff24604e.toInt()
    private var sage=0xffe1eee3.toInt()
    private var weekMode=false
    private fun applyAccent(){
        pine=palette[prefs.getInt("accent",0).coerceIn(0,palette.lastIndex)]
        sage=Color.rgb(225+Color.red(pine)*30/255,225+Color.green(pine)*30/255,225+Color.blue(pine)*30/255)
    }
    private fun ui(textValue:String,size:Int=15,c:Int=ink,strong:Boolean=false)=TextView(this).apply{
        text=textValue;textSize=size.toFloat();setTextColor(c)
        typeface=Typeface.create(if(strong)"sans-serif-medium" else "sans-serif",Typeface.NORMAL)
        gravity=Gravity.CENTER_VERTICAL
        setLineSpacing(dp(2).toFloat(),1f)
    }
    private fun View.press(fill:Int=0,r:Int=14,click:()->Unit){
        background=android.graphics.drawable.RippleDrawable(android.content.res.ColorStateList.valueOf((pine and 0xffffff) or 0x22000000),shape(fill,r),shape(Color.WHITE,r))
        isFocusable=true;setOnClickListener{click()}
    }
    private fun glyph(kind:String,tint:Int)=object:View(this){
        override fun onDraw(c:Canvas){
            val n=dp(22).toFloat()
            c.translate((width-n)/2f,(height-n)/2f);c.scale(n/24,n/24)
            val p=Paint(Paint.ANTI_ALIAS_FLAG).apply{color=tint;strokeWidth=1.8f;style=Paint.Style.STROKE;strokeCap=Paint.Cap.ROUND;strokeJoin=Paint.Join.ROUND}
            when(kind){
                "more"->{p.style=Paint.Style.FILL;for(x in listOf(5f,12f,19f))c.drawCircle(x,12f,1.7f,p)}
                "settings"->for((y,x) in listOf(6f to 9f,12f to 16f,18f to 7f)){c.drawLine(3f,y,x-2,y,p);c.drawLine(x+2,y,21f,y,p);c.drawCircle(x,y,2f,p)}
                "source"->{c.drawRoundRect(3f,5f,21f,21f,4f,4f,p);c.drawLine(3f,10f,21f,10f,p);for(x in listOf(8f,16f))c.drawLine(x,3f,x,7f,p)}
                "refresh"->{c.drawArc(4f,4f,20f,20f,-40f,290f,false,p);c.drawLine(18f,3f,18f,8f,p);c.drawLine(13f,8f,18f,8f,p)}
                "close"->{c.drawLine(6f,6f,18f,18f,p);c.drawLine(6f,18f,18f,6f,p)}
                else->{val x=if(kind=="left")9f else 15f;val b=24f-x;c.drawLine(b,6f,x,12f,p);c.drawLine(x,12f,b,18f,p)}
            }
        }
    }
    private fun more(anchor:View){
        val panel=box().apply{background=surface();setPadding(dp(6),dp(6),dp(6),dp(6))}
        val pop=PopupWindow(panel,dp(182),-2,true).apply{
            setBackgroundDrawable(android.graphics.drawable.ColorDrawable(Color.TRANSPARENT))
            isOutsideTouchable=true;elevation=dp(8).toFloat()
        }
        fun option(icon:String,title:String,go:()->Unit){
            val line=box(true)
            line.put(glyph(icon,pine),45,48)
            line.put(ui(title),0,-2,1f)
            line.press{pop.dismiss();go()}
            panel.put(line,h=48)
        }
        option("settings","设置"){settings()}
        option("source","日历源"){manage()}
        panel.put(View(this).apply{setBackgroundColor(rule)},h=1)
        option("refresh","立即同步"){
            loadSystem();render()
            val list=sources
            if(list.length()==0)toast(if(connected)"正在刷新系统日历" else "请先添加日历源")
            for(id in list.keys())sync(id,list.getString(id))
        }
        pop.showAsDropDown(anchor,0,0,Gravity.END)
    }
    private fun settings(){
        val dialog=Dialog(this,android.R.style.Theme_Material_Light_Dialog_NoActionBar)
        val wrap=box().apply{
            background=shape(0xfff5f8f5.toInt(),26)
            setPadding(dp(16),dp(10),dp(16),dp(16))
        }
        val top=box(true)
        top.put(ui("设置",22,ink,true),0,56,1f)
        top.put(glyph("close",muted).apply{contentDescription="关闭设置";press{dialog.dismiss()}},48,48)
        wrap.put(top)
        val panel=box()
        fun section(name:String):LinearLayout{
            panel.put(ui(name,13,muted,true),h=36,gap=5)
            val part=box().apply{background=surface();setPadding(dp(15),dp(5),dp(12),dp(5))}
            panel.put(part);return part
        }
        fun entry(part:LinearLayout,title:String,go:()->Unit){
            val line=box(true)
            line.put(ui(title),0,-2,1f)
            line.put(glyph("right",muted),36,50)
            line.press{dialog.dismiss();go()};part.put(line)
        }
        fun flag(part:LinearLayout,key:String,title:String,default:Boolean=false){
            val toggle=Switch(this).apply{
                text=title;textSize=15f;setTextColor(ink);minimumHeight=dp(52)
                switchPadding=dp(8);isChecked=prefs.getBoolean(key,default)
                val states=arrayOf(intArrayOf(android.R.attr.state_checked),intArrayOf())
                thumbTintList=android.content.res.ColorStateList(states,intArrayOf(pine,Color.WHITE))
                trackTintList=android.content.res.ColorStateList(states,intArrayOf((pine and 0xffffff) or 0x66000000,0xffc7d3cb.toInt()))
                setOnCheckedChangeListener{_,value->prefs.edit().putBoolean(key,value).apply();render()}
            }
            part.put(toggle)
        }
        val look=section("外观与字体")
        look.put(ui("主题色",15),h=40)
        val colors=box(true)
        palette.forEachIndexed{i,c->
            val choice=ui(if(c==pine)"✓" else "",18,Color.WHITE,true).apply{
                background=shape(c,18);gravity=Gravity.CENTER
            }
            colors.put(box().apply{
                gravity=Gravity.CENTER
                put(choice,32,32);contentDescription=listOf("松绿","蓝","紫","玫瑰","琥珀")[i]
                isSelected=c==pine
                press{prefs.edit().putInt("accent",i).apply();applyAccent();render();dialog.dismiss();settings()}
            },0,48,1f)
        }
        look.put(colors)
        entry(look,"字体、字号与粗细"){appearance()}
        val layout=section("日历排版")
        flag(layout,"sun","周日作为每周第一天")
        flag(layout,"weekend","高亮周末",true)
        flag(layout,"lunar","显示农历")
        val agenda=section("日程显示")
        flag(agenda,"compact","紧凑排列")
        flag(agenda,"merge","合并重复日程")
        flag(agenda,"hide","隐藏已结束的日程")
        flag(agenda,"private","隐私模式 · 隐藏日程详情")
        entry(agenda,"日历源与同步"){manage()}
        wrap.put(ScrollView(this).apply{addView(panel)},-1,0,1f)
        dialog.setContentView(wrap)
        val w=dialog.window!!
        w.setBackgroundDrawable(android.graphics.drawable.ColorDrawable(Color.TRANSPARENT))
        w.setGravity(Gravity.BOTTOM);w.setDimAmount(.25f)
        dialog.show()
        val metrics=resources.displayMetrics
        w.setLayout(minOf(metrics.widthPixels,dp(540)),(minOf(window.decorView.height.takeIf{it>0}?:metrics.heightPixels,metrics.heightPixels)*.86).toInt())
    }
    private fun lunar(d:LocalDate):String{
        val cal=android.icu.util.ChineseCalendar()
        cal.timeInMillis=d.atTime(12,0).atZone(ZoneId.systemDefault()).toInstant().toEpochMilli()
        val n=cal.get(android.icu.util.Calendar.DAY_OF_MONTH)
        val m=cal.get(android.icu.util.Calendar.MONTH)
        return when(n){
            1->(if(cal.get(android.icu.util.Calendar.IS_LEAP_MONTH)==1)"闰" else "")+"正二三四五六七八九十冬腊"[m]+"月"
            10->"初十";20->"二十";30->"三十"
            else->"初十廿"[n/10].toString()+"一二三四五六七八九"[n%10-1]
        }
    }

    private val ink=0xff1c352f.toInt()
    private val muted=0xff64746c.toInt()

    private val purple=0xff6579aa.toInt()
    private val orange=0xffc76d43.toInt()
    private var agendaMode=false
    private lateinit var navigation:LinearLayout
    private val rule=0xffe4eae2.toInt()
    private fun surface()=shape(Color.WHITE,20).apply{setStroke(dp(1),rule)}
    private val prefs by lazy { getSharedPreferences("leaf",MODE_PRIVATE) }
    private var day=LocalDate.now()
    private val local=mutableListOf<Event>()

    private var system=listOf<Event>()
    private lateinit var root:LinearLayout
    private lateinit var scroll:ScrollView
    private val sources get()=JSONObject(prefs.getString("feeds","{}")!!)
    private val read="android.permission.READ_CALENDAR"
    private val connected get()=prefs.getBoolean("system",false) && checkSelfPermission(read)==0
    companion object {
        private val feeds=mutableMapOf<String,List<Event>>()
        private val visible=java.util.Collections.newSetFromMap(java.util.WeakHashMap<Main,Boolean>())
        private val worker=Executors.newSingleThreadExecutor()
        private val network=Executors.newFixedThreadPool(3)
        private val parserLock=Any()
        private val calendarWorker=Executors.newSingleThreadExecutor()
        private val syncing=ConcurrentHashMap.newKeySet<String>()
    }
    private fun dp(n:Int)=(n*resources.displayMetrics.density).toInt()
    private fun shape(color:Int,r:Int=18)=GradientDrawable().apply {setColor(color);cornerRadius=dp(r).toFloat()}
    private fun box(horizontal:Boolean=false)=LinearLayout(this).apply {
        orientation=if(horizontal) LinearLayout.HORIZONTAL else LinearLayout.VERTICAL
        gravity=Gravity.CENTER_VERTICAL
    }
    private val hand by lazy { Typeface.createFromAsset(assets,"hand.ttf") }
    private val customFile get()=getFileStreamPath("custom.font")
    private var custom:Typeface?=null
    private fun face(mode:Int):Typeface {
        if(mode==1)return Typeface.DEFAULT
        if(mode==2 && customFile.isFile){
            if(custom==null)custom=Typeface.Builder(customFile).build()
            return custom ?: hand
        }
        return hand
    }
    private class Latin(val font:Typeface):android.text.style.MetricAffectingSpan(){
        override fun updateMeasureState(p:android.text.TextPaint){p.typeface=font}
        override fun updateDrawState(p:android.text.TextPaint){p.typeface=font}
    }
    private val fonts=mutableMapOf<Int,Typeface>()
    private val ascii=Regex("[!-~]+")
    private fun decorate(s:android.text.Spannable, weight:Int){
        s.getSpans(0,s.length,Latin::class.java).forEach{s.removeSpan(it)}
        for(m in ascii.findAll(s)){
            val font=fonts.getOrPut(weight){
                Typeface.Builder(assets,"nunito.ttf").setFontVariationSettings("'wght' $weight").build()
                    ?: Typeface.createFromAsset(assets,"nunito.ttf")
            }
            s.setSpan(Latin(font),m.range.first,m.range.last+1,android.text.Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
        }
    }
    private fun mixed(s:String,mode:Int,weight:Int=500):CharSequence =
        if(mode!=0) s else android.text.SpannableString(s).also{decorate(it,weight)}
    private fun TextView.style(size:Int,heading:Boolean=false){
        textSize=size*prefs.getInt("scale",100)/100f
        val mode=prefs.getInt("font",0)
        typeface=face(mode)
        if(mode==0){
            val weight=when { heading -> 700; size==16 -> 600; size==13 -> 400; else -> 500 }
            if(this !is EditText)text=mixed(text.toString(),mode,weight)
        }
        paint.isFakeBoldText=heading || prefs.getBoolean("heavy",false)
    }
    private fun label(s:String,size:Int=15,c:Int=ink,bold:Boolean=false)=TextView(this).apply {
        text=s
        setTextColor(c)
        gravity=Gravity.CENTER_VERTICAL
        style(size,bold)
    }
    private fun appearance(){
        val panel=box()
        val sample=label("周三  09:30  晨间散步",18,pine).apply{
            gravity=Gravity.CENTER
            background=shape(sage)
        }
        panel.put(sample,h=72)
        val modes=RadioGroup(this)
        val labels=listOf("小赖字体 + Nunito（默认）","跟随系统","自定义字体")
        for((i,title) in labels.withIndex()){
            modes.addView(RadioButton(this).apply{
                id=100+i
                text=title
                buttonTintList=android.content.res.ColorStateList.valueOf(pine)
                minHeight=dp(44)
                isEnabled=i!=2 || customFile.isFile
            })
        }
        modes.check(100+prefs.getInt("font",0))
        panel.put(modes,gap=10)
        lateinit var dialog:AlertDialog
        panel.put(action(if(customFile.exists())"替换字体文件" else "导入 TTF / OTF 字体",sage){
            val picker=Intent(Intent.ACTION_OPEN_DOCUMENT).apply{
                addCategory(Intent.CATEGORY_OPENABLE)
                type="*/*"
            }
            try{
                startActivityForResult(picker,81)
                dialog.dismiss()
            }catch(e:ActivityNotFoundException){toast("请先安装文件选择器")}
        },h=46,gap=4)
        val size=ui("",14)
        val slider=SeekBar(this).apply{
            max=6
            thumbTintList=android.content.res.ColorStateList.valueOf(pine)
            progressTintList=thumbTintList
            progress=(prefs.getInt("scale",100)-90)/5
        }
        val heavy=CheckBox(this).apply{
            text="正文加粗"
            isChecked=prefs.getBoolean("heavy",false)
        }
        fun preview(){
            val percent=90+slider.progress*5
            size.text="字号  $percent%"
            sample.text=mixed("周三  09:30  晨间散步 Walk",modes.checkedRadioButtonId-100)
            sample.typeface=face(modes.checkedRadioButtonId-100)
            sample.textSize=18*percent/100f
            sample.paint.isFakeBoldText=heavy.isChecked
            sample.invalidate()
        }
        panel.put(size,gap=14)
        panel.put(slider,h=44)
        panel.put(heavy,h=44)
        modes.setOnCheckedChangeListener{_,_->preview()}
        heavy.setOnCheckedChangeListener{_,_->preview()}
        slider.setOnSeekBarChangeListener(object:SeekBar.OnSeekBarChangeListener{
            override fun onProgressChanged(v:SeekBar,n:Int,user:Boolean)=preview()
            override fun onStartTrackingTouch(v:SeekBar){}
            override fun onStopTrackingTouch(v:SeekBar){}
        })
        preview()
        dialog=sheet("字体与字号",panel).setPositiveButton("应用"){_,_->
            prefs.edit().putInt("font",modes.checkedRadioButtonId-100)
                .putInt("scale",90+slider.progress*5).putBoolean("heavy",heavy.isChecked).apply()
            render()
        }.setNegativeButton("取消",null).show()
    }
    @Suppress("DEPRECATION")
    override fun onActivityResult(request:Int,result:Int,data:Intent?){
        super.onActivityResult(request,result,data)
        if(request!=81)return
        val uri=data?.data
        if(result!=RESULT_OK || uri==null){appearance();return}
        toast("正在读取字体…")
        worker.execute{
            val tmp=getFileStreamPath("import.font")
            val imported=runCatching{
                contentResolver.openInputStream(uri)!!.use { input ->
                    tmp.outputStream().use { output ->
                        val buffer=ByteArray(32768)
                        var length=0
                        while(true){
                            val n=input.read(buffer)
                            if(n<0)break
                            length+=n
                            require(length<=48*1024*1024)
                            output.write(buffer,0,n)
                        }
                    }
                }
                val magic=java.io.DataInputStream(tmp.inputStream()).use{it.readInt()}
                require(magic==0x00010000 || magic==0x4f54544f || magic==0x74727565)
                val loaded=requireNotNull(Typeface.Builder(tmp).build())
                check(tmp.renameTo(customFile))
                loaded
            }
            tmp.delete()
            runOnUiThread{
                imported.onSuccess{
                    custom=it
                    prefs.edit().putInt("font",2).apply()
                    render()
                    toast("已应用自定义字体")
                }.onFailure{toast("导入失败，请选择 48 MB 以内的有效 TTF 或 OTF 文件")}
                if(!isFinishing && !isDestroyed)appearance()
            }
        }
    }
    private fun LinearLayout.put(v:View,w:Int=-1,h:Int=-2,weight:Float=0f,gap:Int=0) {
        val lp=LinearLayout.LayoutParams(if(w>0)dp(w) else w,if(h>0)dp(h) else h,weight)
        lp.topMargin=dp(gap);addView(v,lp)
    }
    private fun action(s:String,fill:Int=0,c:Int=pine,click:()->Unit)=label(s,15,c,true).apply {
        gravity=Gravity.CENTER;press(fill,24,click)
        isFocusable=true
    }
    private fun toast(s:String)=Toast.makeText(this,s,Toast.LENGTH_LONG).show()
    override fun onCreate(state:Bundle?) {
        super.onCreate(state)
        lastDay=state?.getString("lastDay")?.let{LocalDate.parse(it)}?:LocalDate.now()
        applyAccent();weekMode=state?.getBoolean("weekMode")?:prefs.getBoolean("weekMode",false)
        state?.getString("day")?.let { day=LocalDate.parse(it) }
        val data=JSONArray(prefs.getString("local","[]")!!)
        for(i in 0 until data.length()){
            val v=data.getJSONArray(i)
            local.add(Event(v.getString(0),v.getLong(1),v.getLong(2),v.getBoolean(3),v.getString(4),"",v.getLong(5)))
        }
        agendaMode=state?.getBoolean("agendaMode") ?: false
        root=box()
        root.setPadding(dp(16),dp(10),dp(16),dp(26))
        scroll=ScrollView(this)
        scroll.addView(root)
        val frame=FrameLayout(this)
        navigation=box(true)
        navigation.setBackgroundColor(0xfff8f9f4.toInt())
        navigation.setPadding(dp(16),0,dp(16),0)
        val content=box()
        content.put(scroll,-1,0,1f)
        content.put(navigation,-1,72)
        frame.addView(content,FrameLayout.LayoutParams(-1,-1))
        frame.setOnApplyWindowInsetsListener { view,i ->
            if(android.os.Build.VERSION.SDK_INT>=35){
                val insets=i.getInsets(WindowInsets.Type.systemBars() or WindowInsets.Type.displayCutout())
                view.setPadding(insets.left,insets.top,insets.right,insets.bottom)
            };i
        }
        setContentView(frame)
        state?.getBundle("draft")?.let { draft->
            val id=draft.getLong("id")
            val original=local.find{it.id==id}
            if(id==0L||original!=null)edit(original,draft)
        }
        val list=sources
        FeedJob.schedule(this,list.length()>0)
        for(id in list.keys()) {
            if(id in feeds)continue
            worker.execute {
                val cached=runCatching { synchronized(parserLock){Ical.parse(getFileStreamPath(id).readText(),id).first} }.getOrNull()
                runOnUiThread {
                    if(!sources.has(id))return@runOnUiThread
                    if(cached!=null && id !in feeds){feeds[id]=cached;visible.toList().forEach { it.render() }}
                    if(cached==null && id !in feeds && prefs.getLong("ok$id",0)>0 && !prefs.getBoolean("err$id",false))sync(id,list.getString(id))
                }
            }
        }
    }
    private var draftState:(()->Bundle)?=null
    private var lastDay=LocalDate.now()

    private var nextExpiry=Long.MAX_VALUE
    private val clock=Runnable{refreshTime(false)}
    private fun scheduleClock(){
        root.removeCallbacks(clock)
        if(this !in visible)return
        val now=System.currentTimeMillis()
        root.postDelayed(clock,minOf(60000-now%60000,(nextExpiry-now).coerceAtLeast(1)))
    }
    private fun refreshTime(resume:Boolean){
        root.removeCallbacks(clock)
        val today=LocalDate.now()
        val changed=today!=lastDay
        if(changed&&day==lastDay)day=today
        lastDay=today
        val now=System.currentTimeMillis()
        val list=sources
        for(id in list.keys()){
            val failed=prefs.getBoolean("err$id",false)
            val last=prefs.getLong(if(failed)"retry$id" else "ok$id",0)
            if(syncDue(now,last,failed))sync(id,list.getString(id))
        }
        if(resume||changed)loadSystem()
        if(resume||changed||now>=nextExpiry)render()
        scheduleClock()
    }
    override fun onSaveInstanceState(out:Bundle){out.putString("lastDay",lastDay.toString());draftState?.let{out.putBundle("draft",it())};out.putBoolean("weekMode",weekMode);out.putBoolean("agendaMode",agendaMode);out.putString("day",day.toString());super.onSaveInstanceState(out)}
    override fun onResume(){super.onResume();visible.add(this);refreshTime(true)}
    override fun onPause(){visible.remove(this);root.removeCallbacks(clock);queryVersion++;super.onPause()}
    private fun save(){
        val data=JSONArray()
        for(e in local)data.put(JSONArray(listOf(e.title,e.start,e.end,e.all,e.place,e.id)))
        prefs.edit().putString("local",data.toString()).apply()
        render()
    }
    private fun color(e:Event)=when(e.source){""->pine;"system"->orange;else->purple}
    private fun move(d:LocalDate){day=d;loadSystem();render();scroll.scrollTo(0,0)}
    private fun render(){
        if(isDestroyed || isFinishing)return
        root.removeAllViews()
        val first=day.withDayOfMonth(1)
        val sunday=prefs.getBoolean("sun",false)
        val short=weekMode&&!agendaMode
        val base=if(short)day else first
        val offset=if(sunday)base.dayOfWeek.value%7 else base.dayOfWeek.value-1
        val start=base.minusDays(offset.toLong())
        val cells=if(short)7 else ((offset+first.lengthOfMonth()+6)/7)*7
        val privacy=prefs.getBoolean("private",false)
        val compact=prefs.getBoolean("compact",false)
        val showLunar=prefs.getBoolean("lunar",false)
        val weekend=prefs.getBoolean("weekend",true)
        val agenda=Array(42){mutableListOf<Event>()}
        val combined=local+system+feeds.values.flatten()
        val unique=if(prefs.getBoolean("merge",false))combined.distinctBy{it.mergeKey()} else combined
        val hide=prefs.getBoolean("hide",false)
        val now=System.currentTimeMillis()
        nextExpiry=Long.MAX_VALUE
        for(e in unique){
            if(hide){
                val expiry=e.expiry()
                if(expiry<=now)continue
                nextExpiry=minOf(nextExpiry,expiry)
            }
            val a=(e.date().toEpochDay()-start.toEpochDay()).coerceAtLeast(0)
            val b=(e.date(e.end-1).toEpochDay()-start.toEpochDay()).coerceAtMost(41)
            for(k in a..b)agenda[k.toInt()].add(e)
        }
        scheduleClock()
        navigation.removeAllViews()
        val modes=box(true)
        modes.background=shape(0xffe8eee6.toInt(),24)
        modes.setPadding(dp(4),dp(4),dp(4),dp(4))
        for((index,name) in listOf("月历","周历","日程").withIndex()){
            val picked=index==when{agendaMode->2;weekMode->1;else->0}
            modes.put(action(name,if(picked)Color.WHITE else 0,if(picked)pine else muted){
                agendaMode=index==2
                if(!agendaMode){weekMode=index==1;prefs.edit().putBoolean("weekMode",weekMode).apply()}
                render()
                scroll.scrollTo(0,0)
            },0,40,1f)
        }
        navigation.put(modes,0,48,1f)
        navigation.put(View(this),10,1)
        navigation.put(action("＋  新建",pine,Color.WHITE){edit(null)},90,48)
        val header=box(true)
        header.put(Branch(this,day.monthValue),46,44)
        header.put(label("叶历",18,pine,true),0,44,1f)
        header.put(ui("今天",14,pine,true).apply{gravity=Gravity.CENTER;press(sage,20){move(LocalDate.now())}},62,40)
        val menu=glyph("more",pine)
        menu.contentDescription="更多选项"
        menu.press{more(menu)}
        header.put(menu,48,48)
        root.put(header)
        val month=box(true)
        val heading=box(true)
        heading.put(label("${day.monthValue}月",33,ink,true),-2)
        heading.put(label("   ${day.year}",17,muted),-2)
        heading.setOnClickListener{pick(day){move(it)}}
        month.put(heading,0,64,1f)
        for(dir in listOf(-1L,1L)){
            month.put(glyph(if(dir<0)"left" else "right",ink).apply{
                contentDescription=(if(dir<0)"上一" else "下一")+(if(short)"周" else "个月")
                press{move(if(short)day.plusWeeks(dir) else day.plusMonths(dir))}
            },48,48)
        }
        root.put(month)
        val card=box()
        card.background=surface()
        card.setPadding(dp(3),dp(6),dp(3),dp(9))
        val week=box(true)
        for(s in (if(sunday)"日一二三四五六" else "一二三四五六日"))week.put(ui(s.toString(),13,if(weekend&&s in "六日")pine else muted).apply{gravity=Gravity.CENTER},0,32,1f)
        card.put(week)
        val today=LocalDate.now()
        for(r in 0 until cells/7){
            val row=box(true)
            for(col in 0..6){
                val i=r*7+col
                val date=start.plusDays(i.toLong())
                val active=date==day
                val tone=when{active->0xffffffff.toInt();date==today->pine;date.month!=day.month->0xffabb9ae.toInt();weekend&&date.dayOfWeek.value>=6->pine;else->ink}
                val cell=box()
                cell.gravity=Gravity.CENTER
                val bubble=label(date.dayOfMonth.toString(),16,tone,active||date==today).apply{includeFontPadding=false}
                bubble.gravity=Gravity.CENTER
                if(active||date==today)bubble.background=shape(if(active)pine else sage,18).apply{
                    cornerRadii=FloatArray(8){if(it==2 || it==3 || it==6 || it==7)dp(5).toFloat() else dp(18).toFloat()}
                }
                if(date==today){
                    val tile=FrameLayout(this)
                    tile.addView(bubble,FrameLayout.LayoutParams(dp(34),dp(34),Gravity.CENTER))
                    tile.addView(Branch(this,day.monthValue),FrameLayout.LayoutParams(dp(17),dp(17),Gravity.TOP or Gravity.END))
                    cell.put(tile,-1,34)
                }else cell.put(bubble,34,34)
                if(showLunar)cell.put(ui(lunar(date),10,if(active)pine else muted).apply{gravity=Gravity.CENTER;includeFontPadding=false},-1,16)
                val dots=box(true)
                dots.gravity=Gravity.CENTER
                for(c in agenda[i].map{color(it)}.distinct()){
                    dots.put(View(this).apply{background=shape(c)},5,5)
                    dots.put(View(this),2,1)
                }
                cell.put(dots,-1,7)
                cell.contentDescription="$date，${agenda[i].size} 项日程"
                cell.setOnClickListener{if(date.month!=day.month)move(date) else {day=date;render()}}
                row.put(cell,0,if(showLunar)63 else 49,1f)
            }
            card.put(row)
        }
        if(!agendaMode)root.put(card,gap=6)
        val dates=if(agendaMode)(1..first.lengthOfMonth()).map{first.withDayOfMonth(it)} else listOf(day)
        var shown=false
        for(selected in dates){
            val events=agenda[(selected.toEpochDay()-start.toEpochDay()).toInt()]
                .sortedWith(compareByDescending<Event>{it.all}.thenBy{it.start})
            if(agendaMode && events.isEmpty())continue
            shown=true
            val panel=box()
            panel.background=surface()
            panel.setPadding(dp(16),dp(6),dp(16),dp(8))
            val bar=box(true)
            val title=if(selected==today)"今天" else "${selected.monthValue} 月 ${selected.dayOfMonth} 日"
            bar.put(label("$title  ·  周${"一二三四五六日"[selected.dayOfWeek.value-1]}",17,ink,true),0,48,1f)
            bar.put(label("${events.size} 项日程",13,muted),-2)
            panel.put(bar)
            root.put(panel,gap=14)
            if(events.isEmpty())panel.put(label("这一天还没有日程",14,muted).apply{gravity=Gravity.CENTER},h=78)
            for(e in events){
                val row=box(true)
                
                row.minimumHeight=dp(if(compact)50 else 72)
                val times=if(e.all)"全天" else if(e.end-e.start==1L)e.time(e.start) else (if(e.date()<selected)"延续" else e.time(e.start))+"\n"+(if(e.date(e.end-1)>selected)"次日" else e.time(e.end))
                row.put(label(times,13,muted),58)
                val rail=object:View(this){
                    override fun onDraw(canvas:Canvas){
                        val paint=Paint(Paint.ANTI_ALIAS_FLAG)
                        paint.strokeWidth=dp(1).toFloat()
                        paint.color=rule
                        val mid=width/2f
                        val y=height/2f
                        if(e!==events.first())canvas.drawLine(mid,0f,mid,y,paint)
                        if(e!==events.last())canvas.drawLine(mid,y,mid,height.toFloat(),paint)
                        paint.color=color(e)
                        canvas.drawCircle(mid,y,dp(5).toFloat(),paint)
                    }
                }
                row.put(rail,12,-1)
                row.put(View(this),12,1)
                val details=box().apply{val pad=dp(if(compact)6 else 12);setPadding(0,pad,0,pad)}
                details.put(label(if(privacy)"忙碌" else e.title,if(compact)15 else 17,ink,true))
                val source=when(e.source){""->"本地";"system"->"系统日历";else->prefs.getString("name"+e.source,"订阅")}
                if(!privacy&&!compact)details.put(label(listOfNotNull(source,e.place.takeIf{it.isNotBlank()}).joinToString(" · "),13,muted),gap=4)
                row.put(details,0,-2,1f)
                row.setOnClickListener{
                    if(privacy){toast("请先在设置中关闭隐私模式");return@setOnClickListener}
                    when(e.source){
                        "" -> edit(e)
                        "system" -> external(Intent(Intent.ACTION_EDIT,ContentUris.withAppendedId(CalendarContract.Events.CONTENT_URI,e.id))
                            .putExtra(CalendarContract.EXTRA_EVENT_BEGIN_TIME,e.start).putExtra(CalendarContract.EXTRA_EVENT_END_TIME,e.end))
                        else -> AlertDialog.Builder(this).setTitle(e.title).setMessage("此订阅为只读。可以复制到本地，独立修改。")
                            .setPositiveButton("复制并编辑"){_,_->edit(e.copy(source="",id=0))}.setNegativeButton("取消",null).show()
                    }
                }
                panel.put(row)
            }
        }
        if(!shown)root.put(label("本月还没有日程",15,muted).apply{
            gravity=Gravity.CENTER
            background=surface()
        },h=105,gap=12)
        if(connected)root.put(action("在系统日历中新建"){external(Intent(Intent.ACTION_INSERT,CalendarContract.Events.CONTENT_URI).putExtra(CalendarContract.EXTRA_EVENT_BEGIN_TIME,day.atTime(9,0).atZone(ZoneId.systemDefault()).toInstant().toEpochMilli()))},h=46,gap=8)
    }
    private fun external(intent:Intent){try{startActivity(intent)}catch(e:Exception){toast("请先安装支持编辑的系统日历并登录账户")}}
    private fun pick(d:LocalDate,done:(LocalDate)->Unit){
        DatePickerDialog(this,{_,y,m,v->done(LocalDate.of(y,m+1,v))},d.year,d.monthValue-1,d.dayOfMonth).show()
    }
    private fun field(h:String,v:String="")=EditText(this).apply{hint=h;setText(v);isSingleLine=true;style(16);minHeight=dp(50)}
    private fun sheet(title:String,content:LinearLayout):AlertDialog.Builder {
        content.setPadding(dp(22),dp(12),dp(22),dp(12))
        return AlertDialog.Builder(this).setCustomTitle(ui(title,20,ink,true).apply{setPadding(dp(22),dp(20),dp(22),dp(4))}).setView(ScrollView(this).apply{addView(content)})
    }
    private fun edit(e:Event?,draft:Bundle?=null){
        val form=box()
        val title=field("日程标题",e?.title.orEmpty())
        val location=field("地点（可选）",e?.place.orEmpty())
        val all=CheckBox(this).apply{text="全天";style(15);isChecked=e?.all==true}
        var date=e?.date() ?: day
        var until=e?.date(if(e.all)e.end-1 else e.end) ?: date
        var begin=if(e==null||e.all)LocalTime.of(9,0) else Instant.ofEpochMilli(e.start).atZone(ZoneId.systemDefault()).toLocalTime()
        var finish=if(e==null||e.all)LocalTime.of(10,0) else Instant.ofEpochMilli(e.end).atZone(ZoneId.systemDefault()).toLocalTime()
        draft?.let{
            title.setText(it.getString("title"));location.setText(it.getString("location"))
            all.isChecked=it.getBoolean("all")
            date=LocalDate.parse(it.getString("date")!!)
            until=LocalDate.parse(it.getString("until")!!)
            begin=LocalTime.parse(it.getString("begin")!!)
            finish=LocalTime.parse(it.getString("finish")!!)
        }
        form.put(title);form.put(location);form.put(all)
        val lines=box()
        form.put(lines)
        fun refresh(){
            lines.removeAllViews()
            for(isStart in listOf(true,false)){
                val row=box(true)
                row.put(label(if(isStart)"开始" else "结束",14,muted),46)
                row.put(action((if(isStart)date else until).toString(),sage){
                    pick(if(isStart)date else until){
                        if(isStart){date=it;if(until<it)until=it}else until=it
                        refresh()
                    }
                },0,42,1f)
                val t=if(isStart)begin else finish
                if(!all.isChecked) row.put(action(t.toString().take(5)){
                    TimePickerDialog(this,{_,h,m->if(isStart)begin=LocalTime.of(h,m) else finish=LocalTime.of(h,m);refresh()},t.hour,t.minute,true).show()
                },72,44)
                lines.put(row,gap=8)
            }
        }
        all.setOnCheckedChangeListener{_,_->refresh()}
        refresh()
        val existing=e!=null && e.id!=0L
        val builder=sheet(if(existing)"编辑本地日程" else "新建本地日程",form).setPositiveButton("保存",null).setNegativeButton("取消",null)
        if(existing)builder.setNeutralButton("删除"){_,_->AlertDialog.Builder(this).setMessage("删除这条日程？").setPositiveButton("删除"){_,_->local.remove(e);save()}.setNegativeButton("取消",null).show()}
        val dialog=builder.show()
        draftState={Bundle().apply{
            putLong("id",e?.id?:0L)
            putString("title",title.text.toString());putString("location",location.text.toString())
            putBoolean("all",all.isChecked)
            putString("date",date.toString());putString("until",until.toString())
            putString("begin",begin.toString());putString("finish",finish.toString())
        }}
        dialog.setOnDismissListener{draftState=null}
        dialog.getButton(-1).setOnClickListener{
            val name=title.text.toString().trim()
            if(name.isEmpty()){title.error="请填写标题";return@setOnClickListener}
            val zone=ZoneId.systemDefault()
            val a=if(all.isChecked)date.midnight() else date.atTime(begin).atZone(zone).toInstant().toEpochMilli()
            val b=if(all.isChecked)until.plusDays(1).midnight() else until.atTime(finish).atZone(zone).toInstant().toEpochMilli()
            if(b<=a){toast("结束时间应晚于开始时间");return@setOnClickListener}
            if(existing)local.remove(e)
            local.add(Event(name,a,b,all.isChecked,location.text.toString().trim(),"",System.currentTimeMillis()))
            day=date;loadSystem();save();dialog.dismiss()
        }
    }
    @Volatile private var queryVersion=0
    private fun loadSystem(){
        val version=++queryVersion
        if(!connected){system=emptyList();return}
        val from=day.withDayOfMonth(1).minusDays(7).atStartOfDay(ZoneId.systemDefault()).toInstant().toEpochMilli()
        calendarWorker.execute {
            if(version!=queryVersion)return@execute
            val list=mutableListOf<Event>()
            val result=runCatching {
                CalendarContract.Instances.query(contentResolver,arrayOf("title","begin","end","allDay","eventLocation","event_id"),from,from+50*86400000L)?.use{
                    while(it.moveToNext())list.add(Event(it.getString(0)?:"未命名日程",it.getLong(1),validEnd(it.getLong(1),it.getLong(2)),it.getInt(3)==1,it.getString(4).orEmpty(),"system",it.getLong(5)))
                } ?: error("Calendar unavailable")
                list
            }
            runOnUiThread{
                if(version!=queryVersion||isDestroyed||isFinishing||!connected)return@runOnUiThread
                system=result.getOrElse{toast("系统日历暂时不可用");emptyList()}
                render()
            }
        }
    }
    override fun onRequestPermissionsResult(code:Int, permissions:Array<out String>, results:IntArray){
        super.onRequestPermissionsResult(code,permissions,results)
        if(code==7){prefs.edit().putBoolean("system",results.firstOrNull()==0).apply();loadSystem();render()}
    }
    private fun manage(){
        val panel=box()
        lateinit var dialog:AlertDialog
        panel.put(action(if(connected)"隐藏系统日历" else "连接系统日历",sage){
            dialog.dismiss()
            if(connected){prefs.edit().putBoolean("system",false).apply();loadSystem();render()}
            else requestPermissions(arrayOf(read),7)
        },h=46)
        panel.put(label("系统日程由手机日历编辑，账户负责联网同步。",13,muted),gap=8)
        val list=sources
        if(list.length()>0)panel.put(action("全部同步"){
            for(id in list.keys())sync(id,list.getString(id))
            dialog.dismiss()
        },h=44)
        for(id in list.keys()){
            val row=box(true)
            val ok=prefs.getLong("ok$id",0)
            val state=when{ id in syncing->"同步中";prefs.getBoolean("err$id",false)->"同步失败";ok==0L->"等待同步";else->android.text.format.DateFormat.format("MM-dd HH:mm",ok).toString()}
            val skipped=prefs.getInt("skip$id",0)
            row.put(label(prefs.getString("name$id","日历")+"\n"+state+if(skipped>0)" · 跳过 $skipped 项" else "",14,purple),0,-2,1f)
            row.put(action("同步"){dialog.dismiss();sync(id,list.getString(id))},54,50)
            row.put(action("移除",0,orange){
                val current=sources
                current.remove(id)
                prefs.edit().putString("feeds",current.toString()).remove("name$id").remove("ok$id").remove("skip$id").remove("err$id").remove("retry$id").apply()
                FeedJob.schedule(this,current.length()>0)
                feeds.remove(id);deleteFile(id);dialog.dismiss();render()
            },54,50)
            panel.put(row,gap=12)
        }
        panel.put(label("添加 iCal 订阅",17,ink,true),gap=22)
        val name=field("日历名称")
        val link=field("https:// 或 webcal:// 链接")
        link.inputType=android.text.InputType.TYPE_CLASS_TEXT or android.text.InputType.TYPE_TEXT_VARIATION_URI
        panel.put(name);panel.put(link)
        panel.put(action("订阅",sage,ink){
            val address=link.text.toString().trim().replaceFirst(Regex("^webcal://",RegexOption.IGNORE_CASE),"https://")
            val url=runCatching{URL(address)}.getOrNull()
            if(url==null||url.protocol!="https"||url.host.isBlank()||url.userInfo!=null){link.error="请填写有效的 HTTPS 日历链接";return@action}
            if(list.keys().asSequence().any{ list.getString(it)==address }){link.error="已订阅这个地址";return@action}
            val id=java.util.UUID.randomUUID().toString()
            list.put(id,address)
            prefs.edit().putString("feeds",list.toString()).putString("name$id",name.text.toString().trim().ifEmpty{url.host}).apply()
            FeedJob.schedule(this,true)
            dialog.dismiss();sync(id,address)
        },h=46,gap=12)
        dialog=sheet("日历源",panel).setNegativeButton("完成",null).show()
    }
    private fun sync(id:String,url:String)=Transfers.start(applicationContext,id,url){}
    object Transfers {
        private val callbacks=mutableMapOf<String,MutableList<()->Unit>>()
        fun start(context:Context,id:String,url:String,done:()->Unit){
            callbacks.getOrPut(id){mutableListOf()}.add(done)
            if(!syncing.add(id))return
            val prefs=context.getSharedPreferences("leaf",Context.MODE_PRIVATE)
            fun exists()=JSONObject(prefs.getString("feeds","{}")!!).optString(id)==url
            network.execute {
                val result=runCatching{
                    val connection=URL(url).openConnection() as HttpsURLConnection
                    try{
                        connection.connectTimeout=12000;connection.readTimeout=15000
                        require(connection.responseCode in 200..299)
                        val temp=context.getFileStreamPath("$id.part")
                        try{
                            connection.inputStream.bufferedReader().use { reader ->
                                temp.bufferedWriter().use { output ->
                                    val buff=CharArray(8192)
                                    var size=0
                                    while(true){
                                        val n=reader.read(buff)
                                        if(n<0)break
                                        size+=n
                                        require(size<=5_000_000)
                                        output.write(buff,0,n)
                                    }
                                }
                            }
                            synchronized(parserLock){
                                val parsed=Ical.parse(temp.readText(),id)
                                if(exists())check(temp.renameTo(context.getFileStreamPath(id)))
                                parsed
                            }
                        }finally{temp.delete()}
                    }finally{connection.disconnect()}
                }
                android.os.Handler(context.mainLooper).post{
                    syncing.remove(id)
                    val finished=callbacks.remove(id).orEmpty()
                    try{
                        if(!exists()){context.deleteFile(id);return@post}
                        val editor=prefs.edit().putBoolean("err$id",result.isFailure).putLong("retry$id",System.currentTimeMillis())
                        result.onSuccess { (events,skipped) ->
                            editor.putLong("ok$id",System.currentTimeMillis()).putInt("skip$id",skipped)
                            feeds[id]=events
                            visible.firstOrNull()?.toast(if(skipped>0)"同步完成，跳过 $skipped 条不支持的日程" else "日历已同步")
                        }.onFailure {visible.firstOrNull()?.toast("同步失败，请检查链接、网络或日历格式")}
                        editor.apply()
                        visible.toList().forEach { it.render() }
                    }finally{finished.forEach{it()}}
                }
            }
        }
    }
}

class FeedJob:JobService(){
    companion object {
        private const val ID=1701
        fun schedule(context:Context,enabled:Boolean){
            val jobs=context.getSystemService(JobScheduler::class.java)?:return
            if(!enabled){jobs.cancel(ID);return}
            if(jobs.getPendingJob(ID)!=null)return
            jobs.schedule(JobInfo.Builder(ID,ComponentName(context,FeedJob::class.java))
                .setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY)
                .setPersisted(true).setPeriodic(900000L).build())
        }
    }
    private var active:JobParameters?=null
    override fun onStartJob(params:JobParameters):Boolean{
        val prefs=getSharedPreferences("leaf",MODE_PRIVATE)
        val list=JSONObject(prefs.getString("feeds","{}")!!)
        val now=System.currentTimeMillis()
        val ids=list.keys().asSequence().filter{id->
            val failed=prefs.getBoolean("err$id",false)
            syncDue(now,prefs.getLong(if(failed)"retry$id" else "ok$id",0),failed)
        }.toList()
        if(ids.isEmpty())return false
        active=params
        var remaining=ids.size
        for(id in ids)Main.Transfers.start(applicationContext,id,list.getString(id)){
            if(--remaining==0&&active===params){active=null;jobFinished(params,false)}
        }
        return true
    }
    override fun onStopJob(params:JobParameters):Boolean{
        active=null
        return true
    }
}


private class Branch(context:Context,month:Int):View(context){
    private val season=when(month){
        in 3..5 -> 0xff94ba65
        in 6..8 -> 0xff56aa91
        in 9..11 -> 0xffd59850
        else -> 0xff88a9b9
    }.toInt()
    override fun onDraw(canvas:Canvas){
        val scale=minOf(width,height)/40f
        canvas.scale(scale,scale)
        val paint=Paint(Paint.ANTI_ALIAS_FLAG).apply{color=0xff24604e.toInt()}
        val leaf=Path().apply{
            moveTo(14f,29f)
            cubicTo(8f,13f,24f,10f,34f,6f)
            cubicTo(35f,23f,26f,29f,14f,29f)
        }
        canvas.drawPath(leaf,paint)
        paint.color=season
        leaf.reset()
        leaf.moveTo(12f,26f)
        leaf.cubicTo(2f,24f,2f,13f,3f,10f)
        leaf.cubicTo(12f,14f,14f,18f,12f,26f)
        canvas.drawPath(leaf,paint)
        paint.color=0xfff8f9f4.toInt()
        paint.strokeWidth=1.6f
        paint.strokeCap=Paint.Cap.ROUND
        canvas.drawLine(12f,30f,27f,15f,paint)
    }
}