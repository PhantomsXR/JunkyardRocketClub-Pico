const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict'),crypto=require('node:crypto');
const source=fs.readFileSync(__dirname+'/../cloud-code/HeightRankings.js','utf8');
const sandbox={module:{exports:{}},require:()=>({}),console};vm.runInNewContext(source,sandbox);
const {sha256,normalizedDesign}=sandbox.module.exports;
for(const input of ['', 'abc','中文 🚀',...Array.from({length:100},()=>crypto.randomBytes(100).toString('hex'))])
 assert.equal(sha256(input),crypto.createHash('sha256').update(input).digest('hex'));
const input=JSON.parse(fs.readFileSync(__dirname+'/../../../Design/LeaderboardV24/Validation/inputs.json'))[0];
const config=JSON.parse(fs.readFileSync(__dirname+'/../development.json'));
const legal=normalizedDesign(input,config);assert.equal(legal.design.gasId,'air');assert(legal.cost<=60);
for(const change of [d=>d.fill=NaN,d=>d.preparedPressure=49,d=>d.gasId='helium',d=>d.pieces.push(d.pieces[0]),d=>d.nodes.push({definitionId:'J01'}),d=>d.pieces[2].position.x=99]){
 const copy=JSON.parse(JSON.stringify(input));change(copy);assert.throws(()=>normalizedDesign(copy,config));
}
console.log('PASS: SHA-256 matches Node crypto for 103 vectors; valid blueprint accepted; 6 invalid designs rejected');
