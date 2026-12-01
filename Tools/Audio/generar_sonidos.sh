#!/usr/bin/env bash
# TURN OF BLOOD — genera todos los sonidos del juego a partir de los packs CC0 de Kenney (Tools/Kenney_CC0)
# y de síntesis propia. Uso (Git Bash):  bash "Tools/Audio/generar_sonidos.sh"
set -e
cd "$(dirname "$0")/../.."
F=Tools/ffmpeg/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe
K=Tools/Kenney_CC0
IMP=$K/impact-sounds/Audio; UIK=$K/interface-sounds/Audio; RPG=$K/rpg-audio/Audio
UI=Assets/TurnOfBlood/UI/Resources/TOBSonidos
MA=Assets/TurnOfBlood/Characters/Mateo/Resources/TOBSonidos/Mateo
HO=Assets/TurnOfBlood/Environment/Resources/TOBSonidos/Hospital
TMP=Tools/Audio/tmp
mkdir -p "$UI" "$MA" "$HO" "$TMP"
FF="$F -v error -y"
R="aresample=48000"

# ---------- respuestas al impulso para la reverb (convolución)
$FF -f lavfi -i "anoisesrc=d=1.4:color=pink:sample_rate=48000:seed=3" -f lavfi -i "aevalsrc='exp(-t*5.5)':s=48000:d=1.4" \
    -filter_complex "[0][1]amultiply,lowpass=f=5000,highpass=f=150" -ac 1 "$TMP/ir_pasillo.wav"
$FF -f lavfi -i "anoisesrc=d=5:color=pink:sample_rate=48000:seed=7" -f lavfi -i "aevalsrc='exp(-t*1.25)*(1-exp(-t*30))':s=48000:d=5" \
    -filter_complex "[0][1]amultiply,lowpass=f=3500,highpass=f=80" -ac 1 "$TMP/ir_grande.wav"

# rev <entrada> <salida> <ir> <seco> <húmedo> [filtros previos]
rev() { $FF -i "$1" -i "$TMP/$3.wav" -filter_complex "[0]$R,aformat=channel_layouts=mono${6:+,$6},apad=pad_dur=1.5[d];[1]$R[i];[d][i]afir=dry=$4:wet=$5:irnorm=1" -ac 1 -c:a pcm_f32le "$2"; }
# mezcla de varias capas: mix <salida> <filtro final> entrada[:retardo_ms[:volumen]] ...
mix() {
  local out=$1 post=$2; shift 2
  local args=() fc="" n=0 i s file dly vol
  for s in "$@"; do
    IFS=':' read -r file dly vol <<< "$s"
    args+=(-i "$file")
    fc+="[$n]$R,aformat=channel_layouts=mono,adelay=${dly:-0},volume=${vol:-1}[a$n];"; n=$((n+1))
  done
  local ins=""; for ((i=0;i<n;i++)); do ins+="[a$i]"; done
  $FF "${args[@]}" -filter_complex "${fc}${ins}amix=inputs=$n:normalize=0:duration=longest,$post" -ac 1 -c:a pcm_f32le "$out"
}

echo "== interfaz"
mix "$TMP/ui_mover.wav"   "lowpass=f=3200,highpass=f=300,volume=1.4" "$UIK/tick_002.ogg"
rev "$TMP/ui_mover.wav" "$UI/UI_Mover.wav" ir_pasillo 1 0.25
$FF -f lavfi -i "aevalsrc='0.9*sin(2*PI*62*t)*exp(-t*16)':s=48000:d=0.5" -ac 1 "$TMP/thump.wav"
mix "$TMP/ui_aceptar.wav" "lowpass=f=4500,volume=1.2" "$IMP/impactWood_light_002.ogg" "$TMP/thump.wav:0:0.8" "$UIK/click_003.ogg:0:0.35"
rev "$TMP/ui_aceptar.wav" "$UI/UI_Aceptar.wav" ir_pasillo 1 0.4
mix "$TMP/ui_atras.wav" "lowpass=f=2500,volume=1.3" "$IMP/impactSoft_medium_001.ogg" "$UIK/back_002.ogg:0:0.3"
rev "$TMP/ui_atras.wav" "$UI/UI_Atras.wav" ir_pasillo 1 0.4
mix "$UI/UI_Cambiar.wav" "lowpass=f=4500,highpass=f=400,volume=1.2" "$UIK/switch_003.ogg"
$FF -f lavfi -i "aevalsrc='0.9*sin(2*PI*41*t)*exp(-t*1.8)+0.3*sin(2*PI*82.7*t)*exp(-t*2.5)':s=48000:d=3" -ac 1 "$TMP/boom.wav"
mix "$TMP/ui_dialogo.wav" "lowpass=f=2200,volume=1.1" "$TMP/boom.wav" "$IMP/impactMetal_heavy_002.ogg:0:0.6"
$FF -i "$TMP/ui_dialogo.wav" -af "asetrate=48000*0.7,$R" "$TMP/ui_dialogo_lento.wav"
rev "$TMP/ui_dialogo_lento.wav" "$UI/UI_Dialogo.wav" ir_grande 0.8 0.7

echo "== pasos y cuerpo"
for i in 0 1 2 3 4; do
  rev "$IMP/footstep_concrete_00$i.ogg" "$MA/Paso_$i.wav" ir_pasillo 1 0.18 "equalizer=f=140:t=q:w=1:g=5,lowpass=f=7000,volume=1.3"
  c=$(( (i % 4) + 1 ))
  mix "$TMP/correr_$i.wav" "equalizer=f=140:t=q:w=1:g=6,lowpass=f=7500,volume=1.4" "$IMP/footstep_concrete_00$i.ogg" "$RPG/cloth$c.ogg:0:0.45"
  rev "$TMP/correr_$i.wav" "$MA/Paso_Correr_$i.wav" ir_pasillo 1 0.18
done
mix "$TMP/caida.wav" "equalizer=f=120:t=q:w=1:g=6,lowpass=f=6000,volume=1.2" "$IMP/impactSoft_heavy_000.ogg" "$IMP/footstep_concrete_001.ogg:15:0.9" "$IMP/footstep_concrete_003.ogg:70:0.7" "$RPG/cloth2.ogg:0:0.5"
rev "$TMP/caida.wav" "$MA/Caida.wav" ir_pasillo 1 0.25
# exhalación corta para el salto (ruido filtrado con envolvente)
$FF -f lavfi -i "anoisesrc=d=0.6:color=pink:sample_rate=48000:seed=11" -f lavfi -i "aevalsrc='sin(PI*min(t/0.45,1))^2':s=48000:d=0.6" -filter_complex "[0]bandpass=f=900:w=1200[n];[n][1]amultiply,volume=0.5" -ac 1 "$TMP/exhala.wav"
mix "$MA/Salto.wav" "lowpass=f=7000" "$RPG/cloth3.ogg:0:0.8" "$TMP/exhala.wav:40:0.9"
# respiración agitada en bucle (dos respiraciones en 3 s): inspira agudo, espira grave
$FF -f lavfi -i "anoisesrc=d=3:color=pink:sample_rate=48000:seed=5" -f lavfi -i "anoisesrc=d=3:color=pink:sample_rate=48000:seed=9" \
    -f lavfi -i "aevalsrc='pow(max(0,sin(2*PI*(t-0.00)/1.5)),3)*0.55':s=48000:d=3" -f lavfi -i "aevalsrc='pow(max(0,sin(2*PI*(t-0.75)/1.5)),2)*0.9':s=48000:d=3" \
    -filter_complex "[0]bandpass=f=1900:w=1800[i];[1]bandpass=f=750:w=900[e];[i][2]amultiply[a];[e][3]amultiply[b];[a][b]amix=inputs=2:normalize=0,lowpass=f=5000,volume=0.9" -ac 1 -c:a pcm_f32le "$MA/Respiracion.wav"

echo "== equipo"
mix "$MA/Linterna_Sacar.wav"   "lowpass=f=8000,volume=1.2" "$RPG/clothBelt.ogg" "$RPG/beltHandle1.ogg:180:0.9"
mix "$MA/Linterna_Guardar.wav" "lowpass=f=8000,volume=1.2" "$RPG/beltHandle2.ogg" "$RPG/clothBelt2.ogg:120:0.8"
$FF -i "$RPG/metalClick.ogg" -af "$R,asetrate=48000*1.35,$R,highpass=f=600,volume=1.5" -ac 1 "$TMP/clic_alto.wav"
mix "$MA/Linterna_On.wav"  "volume=1.2" "$TMP/clic_alto.wav" "$UIK/switch_002.ogg:0:0.4"
$FF -i "$TMP/clic_alto.wav" -af "asetrate=48000*0.85,$R" -ac 1 "$TMP/clic_bajo.wav"
mix "$MA/Linterna_Off.wav" "volume=1.2" "$TMP/clic_bajo.wav" "$UIK/switch_004.ogg:0:0.4"
mix "$MA/Camara_Sacar.wav"   "lowpass=f=8000,volume=1.2" "$RPG/handleSmallLeather.ogg" "$RPG/clothBelt.ogg:100:0.7"
mix "$MA/Camara_Guardar.wav" "lowpass=f=8000,volume=1.2" "$RPG/handleSmallLeather2.ogg" "$RPG/cloth4.ogg:80:0.7"
mix "$MA/Camara_Subir.wav" "lowpass=f=6000,volume=0.9" "$RPG/cloth1.ogg"
mix "$MA/Camara_Bajar.wav" "lowpass=f=6000,volume=0.9" "$RPG/cloth2.ogg"
# encendido de la visión nocturna: clic + pitido doble de grabación + zumbido eléctrico que sube
$FF -f lavfi -i "aevalsrc='0.22*sin(2*PI*(1800*t+5200*t*t))*min(1,t*20)*exp(-t*2.2)+0.18*sin(2*PI*2900*t)*(between(t,0.05,0.12)+between(t,0.18,0.25))':s=48000:d=0.9" -ac 1 "$TMP/nv_on.wav"
$FF -f lavfi -i "anoisesrc=d=0.9:color=white:amplitude=0.08:sample_rate=48000" -af "highpass=f=4000,afade=t=in:d=0.2,afade=t=out:st=0.4:d=0.5" -ac 1 "$TMP/nv_hiss.wav"
mix "$MA/NV_On.wav" "lowpass=f=11000,volume=0.6" "$UIK/switch_005.ogg:0:0.8" "$TMP/nv_on.wav:30" "$TMP/nv_hiss.wav:30"
$FF -f lavfi -i "aevalsrc='0.22*sin(2*PI*(6000*t-4500*t*t))*exp(-t*4)':s=48000:d=0.7" -ac 1 "$TMP/nv_off.wav"
mix "$MA/NV_Off.wav" "lowpass=f=10000,volume=1.1" "$UIK/switch_006.ogg:0:0.8" "$TMP/nv_off.wav:20"
# zumbido continuo de la cámara encendida (bucle de 2 s, frecuencias enteras = bucle perfecto)
$FF -f lavfi -i "aevalsrc='0.025*sin(2*PI*7800*t)+0.012*sin(2*PI*120*t)+0.01*sin(2*PI*15600*t)':s=48000:d=2" -f lavfi -i "anoisesrc=d=2:color=white:amplitude=0.012:sample_rate=48000" \
    -filter_complex "[1]highpass=f=5000[n];[0][n]amix=inputs=2:normalize=0" -ac 1 -c:a pcm_f32le "$MA/Camara_Zumbido.wav"
# motor del zoom (bucle de 1 s)
$FF -f lavfi -i "aevalsrc='0.35*sin(2*PI*230*t+2.5*sin(2*PI*29*t))+0.15*sin(2*PI*460*t)':s=48000:d=1" -f lavfi -i "anoisesrc=d=1:color=pink:amplitude=0.15:sample_rate=48000" \
    -filter_complex "[1]bandpass=f=1800:w=1500[n];[0][n]amix=inputs=2:normalize=0,bandpass=f=900:w=1400,volume=0.8" -ac 1 -c:a pcm_f32le "$MA/Zoom.wav"
mix "$MA/Pila.wav" "lowpass=f=9000,volume=0.5" "$RPG/metalLatch.ogg" "$UIK/click_002.ogg:350:0.8" "$RPG/beltHandle1.ogg:550:0.6"
$FF -f lavfi -i "aevalsrc='0.25*sin(2*PI*(1400-900*t)*t)*between(t,0,0.25)+0.25*sin(2*PI*700*t)*between(t,0.32,0.6)*exp(-(t-0.32)*5)':s=48000:d=0.8" -ac 1 -c:a pcm_f32le "$MA/Pila_Vacia.wav"
mix "$MA/Cuaderno_Sacar.wav" "lowpass=f=9000,volume=1.2" "$RPG/cloth3.ogg:0:0.6" "$RPG/bookOpen.ogg:250"
mix "$MA/Cuaderno_Guardar.wav" "lowpass=f=9000,volume=0.5" "$RPG/bookClose.ogg" "$RPG/cloth4.ogg:200:0.6"
mix "$MA/Cuaderno_Pagina.wav" "lowpass=f=9000" "$RPG/bookFlip2.ogg"

echo "== hospital: ambiente y sustos lejanos"
# tono de sala: zumbido eléctrico + ventilación + grave que respira (34 s -> bucle de 32 s con fundido cruzado)
$FF -f lavfi -i "anoisesrc=color=brown:amplitude=0.45:sample_rate=48000:d=34:seed=2" \
    -f lavfi -i "aevalsrc='0.07*sin(2*PI*60*t)+0.035*sin(2*PI*120*t)+0.015*sin(2*PI*180*t)+0.1*sin(2*PI*38*t)*(0.5+0.5*sin(2*PI*t/16))':s=48000:d=34" \
    -filter_complex "[0]lowpass=f=300,volume='0.6+0.4*sin(2*PI*t/8)':eval=frame[n];[n][1]amix=inputs=2:normalize=0,asplit[x][y];[x]atrim=2:34,asetpts=PTS-STARTPTS[a];[y]atrim=0:2,asetpts=PTS-STARTPTS[b];[a][b]acrossfade=d=2,volume=0.9" \
    -ac 1 -c:a pcm_f32le "$HO/Ambiente_Hospital.wav"
for i in 0 1 2; do
  $FF -i "$IMP/impactMetal_heavy_00$i.ogg" -af "$R,asetrate=48000*0.55,$R,lowpass=f=1500" -ac 1 "$TMP/metal_$i.wav"
  rev "$TMP/metal_$i.wav" "$HO/Lejano_Metal_$i.wav" ir_grande 0.35 1
  $FF -i "$RPG/creak$((i+1)).ogg" -af "$R,asetrate=48000*0.75,$R,lowpass=f=3000" -ac 1 "$TMP/creak_$i.wav"
  rev "$TMP/creak_$i.wav" "$HO/Crujido_$i.wav" ir_grande 0.6 0.8
done
$FF -i "$RPG/doorClose_2.ogg" -af "$R,asetrate=48000*0.7,$R,lowpass=f=1800" -ac 1 "$TMP/puerta.wav"
rev "$TMP/puerta.wav" "$HO/Puerta_Lejana.wav" ir_grande 0.3 1
for i in 0 1; do
  $FF -i "$RPG/footstep0$((i*3+2)).ogg" -af "$R,asetrate=48000*0.9,$R,lowpass=f=1500,volume=0.8" -ac 1 "$TMP/pasos_lej_$i.wav"
  rev "$TMP/pasos_lej_$i.wav" "$HO/Paso_Lejano_$i.wav" ir_grande 0.3 1
done


echo "== música del menú"
# Todo es periódico en 64 s (frecuencias múltiplo de 1/64 Hz y notas con mod(t-T,64)); se generan 128 s,
# se aplica la reverb y se guarda el segundo ciclo: así el bucle no tiene corte ni la cola de reverb se pierde.
P="exp(-mod(t-T,64)*0.8)*(sin(2*PI*N*mod(t-T,64))+0.45*sin(4*PI*N*mod(t-T,64))+0.2*sin(6*PI*N*mod(t-T,64))+0.08*sin(8*PI*N*mod(t-T,64)))"
note() { local e=${P//T/$1}; echo "${e//N/$2}"; }
NOTES="0.34*($(note 4 293.66)+$(note 12 349.23)+$(note 20 220)+$(note 28 277.18)+$(note 36 293.66)+$(note 44 233.08)+$(note 52 220)+0.55*$(note 60 329.63)+0.35*$(note 30 554.37)+0.35*$(note 46 466.16))"
PAD="0.034*((2*mod(73.421875*t,1)-1)+(2*mod(110.15625*t,1)-1)+(2*mod(146.703125*t,1)-1)+0.8*(2*mod(174.703125*t,1)-1)+0.5*(2*mod(164.90625*t,1)-1)*(0.5+0.5*sin(2*PI*t/32)))*(0.65+0.35*sin(2*PI*t/16-PI/2))"
SUB="0.2*sin(2*PI*36.703125*t)*(0.7+0.3*sin(2*PI*t/32))"
HIGH="0.03*pow(max(0,sin(2*PI*(t-4)/64)),6)*(sin(2*PI*1174.65625*t)+sin(2*PI*1244.5*t)+0.5*sin(2*PI*1760*t))"
$FF -f lavfi -i "aevalsrc='$PAD':s=48000:d=128" -f lavfi -i "aevalsrc='$NOTES':s=48000:d=128" -f lavfi -i "aevalsrc='$SUB':s=48000:d=128" \
    -f lavfi -i "anoisesrc=color=pink:amplitude=0.3:sample_rate=48000:d=128:seed=4" -i "$TMP/metal_0.wav" -i "$TMP/metal_2.wav" -i "$TMP/ir_grande.wav" \
    -f lavfi -i "aevalsrc='$HIGH':s=48000:d=128" \
    -filter_complex "[0]lowpass=f=520,lowpass=f=700[pad];[1]lowpass=f=3000[pno];[3]bandpass=f=600:w=700,volume='0.35+0.3*sin(2*PI*t/32)':eval=frame[wind];[4]asplit[m1a][m1b];[m1a]adelay=16000,volume=0.5[m1];[m1b]adelay=80000,volume=0.5[m3];[5]asplit[m2a][m2b];[m2a]adelay=46000,volume=0.45[m2];[m2b]adelay=110000,volume=0.45[m4];[7]lowpass=f=4000[hi];[pad][pno][wind][m1][m2][m3][m4][hi]amix=inputs=8:normalize=0:duration=first[pre];[6]$R[ir1];[pre][ir1]afir=dry=0.5:wet=1:irnorm=1[revA];[revA][2]amix=inputs=2:normalize=0:duration=first,atrim=64:128,asetpts=PTS-STARTPTS,highpass=f=25" \
    -ar 48000 -ac 1 -c:a pcm_f32le "$UI/Musica_Menu.wav"
rm -f "$UI/Ambiente_Menu.wav" "$UI/Ambiente_Menu.wav.meta"
echo "== normalizar"
normalize() {  # normalize <archivo> <pico_dB>
  local f=$1 tgt=$2 loop=$3 mx g trim=",areverse,silenceremove=start_periods=1:start_threshold=-60dB,areverse"
  [ -n "$loop" ] && trim=""
  mx=$($F -hide_banner -i "$f" -af volumedetect -f null - 2>&1 | grep -oE "max_volume: -?[0-9.]+" | awk '{print $2}')
  g=$(awk -v t="$tgt" -v m="$mx" "BEGIN{print t-m}")
  $FF -i "$f" -af "volume=${g}dB${trim}" -ac 1 -ar 48000 -c:a pcm_s16le "$f.tmp.wav" && mv "$f.tmp.wav" "$f"
}
for f in "$UI"/*.wav "$MA"/*.wav "$HO"/*.wav; do
  case "$(basename "$f")" in
    Musica_Menu.wav) t=-3;; Ambiente_Hospital.wav) t=-10;; Camara_Zumbido.wav) t=-16;; Zoom.wav) t=-10;; Respiracion.wav) t=-6;;
    Paso_*|Caida.wav) t=-2;; Lejano_*|Crujido_*|Puerta_*|Paso_Lejano_*) t=-4;; *) t=-3;;
  esac
  case "$(basename "$f")" in Musica_Menu.wav|Ambiente_Hospital.wav|Camara_Zumbido.wav|Zoom.wav|Respiracion.wav) normalize "$f" $t loop;; *) normalize "$f" $t;; esac
done
echo "== listo"
for d in "$UI" "$MA" "$HO"; do ls "$d"/*.wav | wc -l; done
